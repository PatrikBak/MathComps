using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// Implements <see cref="IPreGradingUploadService"/> over the database, one transaction per problem. A dry run
/// writes the rows too and rolls them back, so the database's own constraints are part of it.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="solutions">The reader that numbers the solutions' conversations and messages.</param>
/// <param name="renderCheck">The finder of the texts the site cannot draw.</param>
public class PreGradingUploadService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IAdminSolutionService solutions,
    IPreGradingRenderCheck renderCheck) : IPreGradingUploadService
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProblemUpload>> UploadAsync(
        string groupSlug,
        IReadOnlyList<PreGradingResults> results,
        bool dryRun,
        CancellationToken cancellationToken = default)
    {
        // The group's finished solutions by problem, numbered the way the results name them.
        var problems = (await solutions.ReadProblemsAsync(groupSlug, cancellationToken))
            .ToDictionary(problem => problem.Problem);

        // One problem after another, each on its own.
        return await results
            .ToAsyncEnumerable()
            .Select(async (PreGradingResults one, CancellationToken _) =>
                // Is the problem one of the group's?
                problems.TryGetValue(one.Problem, out var problem)
                    // Then its results are checked and written
                    ? await UploadProblemAsync(one, problem, dryRun, cancellationToken)
                    // Results about any other problem are refused outright
                    : new RefusedUpload(one.Problem, [new ProblemNotInGroup()]))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Checks one problem's results and, with nothing wrong, adds them as a run of the problem.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <param name="problem">The problem's finished solutions.</param>
    /// <param name="dryRun">Whether to keep nothing.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>What became of the results.</returns>
    private async Task<ProblemUpload> UploadProblemAsync(
        PreGradingResults results, ProblemSolutions problem, bool dryRun, CancellationToken cancellationToken)
    {
        // The texts the site cannot draw.
        var unrendered = await renderCheck.FindUnrenderedAsync(results, cancellationToken);

        // The results as rows, unless something is wrong with them.
        var checkedResults = PreGradingResultsCheck.Check(results, problem, unrendered);

        // Every case of the check.
        return checkedResults switch
        {
            // Nothing is written for results with anything wrong
            RejectedResults rejected => new RefusedUpload(problem.Problem, rejected.Refusals),

            // Fit to be written
            AcceptedResults accepted => await AddRunAsync(problem, accepted, dryRun, cancellationToken),

            // A new case is a bug here.
            _ => throw new ArgumentOutOfRangeException(nameof(results), checkedResults, "Unknown check result."),
        };
    }

    /// <summary>
    /// Adds a grading run to a problem in one transaction. A solution a grader has touched keeps the proposal it has,
    /// so the run's own proposal for it is left out.
    /// </summary>
    /// <param name="problem">The problem's finished solutions.</param>
    /// <param name="accepted">The run's rows.</param>
    /// <param name="dryRun">Whether to roll the run back.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>What became of the run.</returns>
    private async Task<ProblemUpload> AddRunAsync(
        ProblemSolutions problem, AcceptedResults accepted, bool dryRun, CancellationToken cancellationToken)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // One transaction for the reads and the write, so the lock below spans both.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // The entries the run proposes something for.
        List<Guid> entryIds = [.. accepted.Proposals.Select(proposal => proposal.EntryId)];

        // Lock them, so no grader takes or marks one of their solutions until the run is in.
        await HostedGrading.LockEntriesAsync(dbContext, entryIds, cancellationToken);

        // Is this very run in already?
        if (await dbContext.PreGradings.AnyAsync(
                run => run.ProblemId == problem.ProblemId && run.FinishedAt == accepted.PreGrading.FinishedAt,
                cancellationToken))
            return new RefusedUpload(problem.Problem, [new AlreadyUploaded(accepted.PreGrading.FinishedAt)]);

        // The solutions a grader has touched.
        var touched = await HostedGrading.ReadTouchedAsync(dbContext, entryIds, cancellationToken);

        // The entries an earlier run proposes something for on this problem.
        var proposed = await dbContext.GradeProposals
            .Where(proposal => proposal.PreGrading.ProblemId == problem.ProblemId)
            .Select(proposal => proposal.EntryId)
            .ToListAsync(cancellationToken);

        // The ones whose graders keep the proposal they have.
        var kept = proposed.Where(entryId => touched.Contains((entryId, problem.ProblemId))).ToHashSet();

        // The new run.
        dbContext.PreGradings.Add(accepted.PreGrading);

        // Its proposals for everything else, each with its lines and remarks.
        dbContext.GradeProposals.AddRange(accepted.Proposals.Where(proposal => !kept.Contains(proposal.EntryId)));

        // Write them all.
        await dbContext.SaveChangesAsync(cancellationToken);

        // Keep the run only on a real upload; leaving the transaction otherwise rolls it back.
        if (!dryRun)
            await transaction.CommitAsync(cancellationToken);

        // What the run added and what it left as it was.
        return new AcceptedUpload(
            problem.Problem,
            problem.Solutions.Count,
            [.. accepted.Uploaded.Where(proposal => !kept.Contains(proposal.EntryId))],
            [.. accepted.Uploaded.Where(proposal => kept.Contains(proposal.EntryId))]);
    }
}

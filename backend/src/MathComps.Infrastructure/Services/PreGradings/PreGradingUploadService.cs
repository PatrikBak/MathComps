using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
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
    /// Checks one problem's results and, with nothing wrong, replaces what the problem had.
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
        switch (checkedResults)
        {
            // Nothing is written for results with anything wrong
            case RejectedResults rejected:
                return new RefusedUpload(problem.Problem, rejected.Refusals);

            // Fit to be written
            case AcceptedResults accepted:
                // The run these results take the place of.
                var replaced = await ReplaceAsync(problem.ProblemId, accepted, dryRun, cancellationToken);

                // The upload, with how much of the problem it covers.
                return new AcceptedUpload(problem.Problem, replaced, problem.Solutions.Count, accepted.Uploaded);

            // A new case is a bug here.
            default:
                throw new ArgumentOutOfRangeException(nameof(results), checkedResults, "Unknown check result.");
        }
    }

    /// <summary>
    /// Swaps a problem's grading run for a new one in one transaction.
    /// </summary>
    /// <param name="problemId">The problem.</param>
    /// <param name="accepted">The new run's rows.</param>
    /// <param name="dryRun">Whether to roll the swap back.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The run that was there before, or null when there was none.</returns>
    private async Task<ReplacedRun?> ReplaceAsync(
        Guid problemId, AcceptedResults accepted, bool dryRun, CancellationToken cancellationToken)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // One transaction, so the problem never stands without either run.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // The run the problem holds now.
        var current = dbContext.PreGradings.Where(preGrading => preGrading.ProblemId == problemId);

        // What it was, for the report.
        var replaced = await current
            .Select(preGrading => new ReplacedRun(preGrading.FinishedAt, preGrading.GitCommit))
            .SingleOrDefaultAsync(cancellationToken);

        // Its row goes first, with everything under it, since a problem holds one at a time.
        await current.ExecuteDeleteAsync(cancellationToken);

        // The new run.
        dbContext.PreGradings.Add(accepted.PreGrading);

        // Its proposals, each with its lines and remarks.
        dbContext.GradeProposals.AddRange(accepted.Proposals);

        // Write them all.
        await dbContext.SaveChangesAsync(cancellationToken);

        // Keep the swap only on a real run; leaving the transaction otherwise rolls it back.
        if (!dryRun)
            await transaction.CommitAsync(cancellationToken);

        // What was there before.
        return replaced;
    }
}

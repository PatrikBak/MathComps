using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// What the AI proposes to graders, which no student ever reads.
/// </summary>
internal static class GradeProposals
{
    /// <summary>
    /// Reads what the AI proposes for one entry's solution to one problem, out of the newest grading run that
    /// proposes anything for it.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="entryId">The entry.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="graderId">The grader reading it, to whom a change of the scheme may be new.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The proposal, or null when there is none.</returns>
    public static async Task<GradeProposalDto?> ReadAsync(
        MathCompsDbContext dbContext,
        Guid entryId,
        Guid problemId,
        Guid graderId,
        CancellationToken cancellationToken)
    {
        // The newest proposal for the entry on the problem, with when its run finished, its points and its remarks,
        // the messages in the order the student's conversations hold them.
        var proposal = await dbContext.GradeProposals
            .AsNoTracking()
            .Where(candidate => candidate.EntryId == entryId && candidate.PreGrading.ProblemId == problemId)
            .OrderByDescending(candidate => candidate.PreGrading.FinishedAt)
            .Select(candidate => new
            {
                candidate.PreGrading.FinishedAt,
                candidate.Summary,
                candidate.NeedsDecision,
                candidate.FeedbackIdeas,
                Points = candidate.Points
                    .OrderBy(point => point.Position)
                    .Select(point => new
                    {
                        point.Kind,
                        point.Points,
                        point.Text,
                        Turns = point.Turns
                            .OrderBy(link => link.Turn.Session.CreatedAt)
                            .ThenBy(link => link.Turn.SessionId)
                            .ThenBy(link => link.Turn.Sequence)
                            .Select(link => new GradeProposalTurnDto(
                                link.Turn.SessionId, link.TurnId, link.Turn.Sequence))
                            .ToList(),
                    })
                    .ToList(),
                Remarks = candidate.Remarks
                    .OrderBy(remark => remark.Turn.Session.CreatedAt)
                    .ThenBy(remark => remark.Turn.SessionId)
                    .ThenBy(remark => remark.Turn.Sequence)
                    .ThenBy(remark => remark.Id)
                    .Select(remark => new GradeProposalRemarkDto(
                        new GradeProposalTurnDto(remark.Turn.SessionId, remark.TurnId, remark.Turn.Sequence),
                        remark.Category,
                        remark.Text))
                    .ToList(),
            })
            // Its points and remarks come back with it, in one statement
            .AsSingleQuery()
            .FirstOrDefaultAsync(cancellationToken);

        // Nothing is proposed for the solution.
        if (proposal is null)
            return null;

        // What the student earned on their own.
        var theirWork = new List<GradeProposalPointDto>();

        // What came from the examiner.
        var examinerHelp = new List<GradeProposalPointDto>();

        // What the solution lacks.
        var missing = new List<GradeProposalMissingDto>();

        // Sort each point into the list for its kind, keeping the proposal's order.
        foreach (var point in proposal.Points)
        {
            // The list the point's kind puts it in
            switch (point.Kind)
            {
                // Earned by the student, and the database requires its worth
                case GradeProposalPointKind.TheirWork:
                    theirWork.Add(new GradeProposalPointDto(point.Points!.Value, point.Text, point.Turns));
                    break;

                // Came from the examiner, with points on the same terms
                case GradeProposalPointKind.Help:
                    examinerHelp.Add(new GradeProposalPointDto(point.Points!.Value, point.Text, point.Turns));
                    break;

                // Lacking, which scores nothing
                case GradeProposalPointKind.Missing:
                    missing.Add(new GradeProposalMissingDto(point.Text, point.Turns));
                    break;

                // A kind nothing here knows
                default:
                    throw new InvalidOperationException($"Unknown grade proposal point kind {point.Kind}.");
            }
        }

        // The part of the suggested mark that came from the examiner.
        var help = examinerHelp.Sum(point => point.Points);

        // Every scheme the problem has stood under, oldest first.
        List<GradeSchemeDto> schemes =
            [.. (await ReadSchemesAsync(dbContext, [problemId], cancellationToken))[problemId]];

        // The one the proposal's run graded by.
        var madeBy = schemes.Last(candidate => candidate.Since <= proposal.FinishedAt);

        // The one the problem stands under now.
        var current = schemes[^1];

        // A text that was left and came back stands since its return, so where both say the same, date it from there.
        var scheme = madeBy.Text == current.Text ? current : madeBy;

        // Newer only where it says something else, and new to the grader until they have opened the change.
        var newerScheme = scheme == current
            ? null
            : new NewerGradeSchemeDto(
                current.Text,
                current.Since,
                IsNew: !await dbContext.GradeSchemeSeenMarks.AnyAsync(
                    mark => mark.GraderId == graderId
                        && mark.ProblemId == problemId
                        && mark.SchemeSince == scheme.Since
                        && mark.NewerSchemeSince == current.Since,
                    cancellationToken));

        // The proposal, with the mark its points add up to.
        return new GradeProposalDto(
            scheme,
            newerScheme,
            theirWork.Sum(point => point.Points) + help,
            help,
            proposal.Summary,
            theirWork,
            examinerHelp,
            missing,
            proposal.NeedsDecision,
            proposal.FeedbackIdeas,
            proposal.Remarks);
    }

    /// <summary>
    /// Reads the marking schemes problems have stood under, one for each stretch of grading runs that graded by the
    /// same text.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="problemIds">The problems.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>
    /// Each problem's schemes, oldest first, so the last is the one it stands under; none where no run graded it.
    /// </returns>
    public static async Task<ILookup<Guid, GradeSchemeDto>> ReadSchemesAsync(
        MathCompsDbContext dbContext, IReadOnlyCollection<Guid> problemIds, CancellationToken cancellationToken)
    {
        // The problems' ids as the query takes them.
        List<Guid> ids = [.. problemIds];

        // Every run of the problems with its scheme, oldest first.
        var runs = await dbContext.PreGradings
            .AsNoTracking()
            .Where(run => ids.Contains(run.ProblemId))
            .OrderBy(run => run.FinishedAt)
            .Select(run => new { run.ProblemId, run.Scheme, run.FinishedAt })
            .ToListAsync(cancellationToken);

        // Of each problem's runs, those that changed the text, which is when it began to stand.
        return runs
            .GroupBy(run => run.ProblemId)
            .SelectMany(problem => problem
                .Where((run, index) => index == 0 || run.Scheme != problem.ElementAt(index - 1).Scheme))
            .ToLookup(run => run.ProblemId, run => new GradeSchemeDto(run.Scheme, run.FinishedAt));
    }

    /// <summary>
    /// Reads what the AI suggests telling each student now: of the grading runs with a proposal for a solution, the
    /// newest one's ideas.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="problemIds">The problems.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>
    /// The ideas of each solution with a proposal, by its problem and entry; null where the proposal has none.
    /// </returns>
    public static async Task<IReadOnlyDictionary<(Guid ProblemId, Guid EntryId), string?>> ReadIdeasAsync(
        MathCompsDbContext dbContext, IReadOnlyCollection<Guid> problemIds, CancellationToken cancellationToken)
    {
        // The problems' ids as the query takes them.
        List<Guid> ids = [.. problemIds];

        // Every proposal about them, with when its run finished.
        var proposals = await dbContext.GradeProposals
            .AsNoTracking()
            .Where(proposal => ids.Contains(proposal.PreGrading.ProblemId))
            .Select(proposal => new
            {
                proposal.PreGrading.ProblemId,
                proposal.EntryId,
                proposal.PreGrading.FinishedAt,
                proposal.FeedbackIdeas,
            })
            .ToListAsync(cancellationToken);

        // Of each solution's proposals, the newest one's ideas.
        return proposals
            .GroupBy(proposal => (proposal.ProblemId, proposal.EntryId))
            .ToDictionary(runs => runs.Key, runs => runs.MaxBy(proposal => proposal.FinishedAt)!.FeedbackIdeas);
    }
}

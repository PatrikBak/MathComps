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
    /// Reads what the AI proposes for one entry's solution to one problem.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="entryId">The entry.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The proposal, or null when there is none.</returns>
    public static async Task<GradeProposalDto?> ReadAsync(
        MathCompsDbContext dbContext, Guid entryId, Guid problemId, CancellationToken cancellationToken)
    {
        // The proposal for the entry out of the problem's run, with its scheme, its points and its remarks, the
        // messages in the order the student's conversations hold them.
        var proposal = await dbContext.GradeProposals
            .AsNoTracking()
            .Where(candidate => candidate.EntryId == entryId && candidate.PreGrading.ProblemId == problemId)
            .Select(candidate => new
            {
                candidate.PreGrading.Scheme,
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
            // In one statement, so a run replaced mid-read comes back whole or not at all
            .AsSingleQuery()
            .SingleOrDefaultAsync(cancellationToken);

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

        // The proposal, with the mark its points add up to.
        return new GradeProposalDto(
            proposal.Scheme,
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
}

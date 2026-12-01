using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Organizations;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.ResultsMails;

/// <summary>
/// The read of which entries their graders are done with. It judges complete and the total by the results' own
/// rules, over the same cells the results show.
/// </summary>
internal static class CompletedEntries
{
    /// <summary>
    /// Reads which of some entries are complete and have a student to mail.
    /// </summary>
    /// <param name="dbContext">The operation's database context, grades saved in its open transaction included.</param>
    /// <param name="members">
    /// <inheritdoc cref="HostedGrading.FindGradedEntryAsync" path="/param[@name='members']"/>
    /// </param>
    /// <param name="entryIds">The entries.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>
    /// Each entry that is complete with something scored, where its student has an address to write to.
    /// </returns>
    public static async Task<IReadOnlyList<CompletedEntry>> ReadAsync(
        MathCompsDbContext dbContext,
        IOrganizationMemberService members,
        IReadOnlyCollection<Guid> entryIds,
        CancellationToken cancellationToken)
    {
        // The entries, each with its student, where its round ran, and its round's problems
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => entryIds.Contains(entry.Id))
            .Select(entry => new
            {
                Entry = new HostedGrading.SpentEntry(
                    entry.Id,
                    entry.UserId,
                    entry.RoundId,
                    entry.StartedAt,
                    entry.FinishedAt,
                    entry.Round.HostedGroup!.ClosesAt,
                    entry.Round.HostedGroup.ClockMinutes),
                // A deleted account keeps no address to write to
                Email = entry.User.IsDeleted ? null : entry.User.Email,
                entry.User.CountryCode,
                entry.User.Username,
                CompetitionPath = entry.Round.Competition.Path,
                SeasonStartYear = entry.Round.Season.StartYear,
                ProblemIds = entry.Round.Problems.Select(problem => problem.Id).ToList(),
            })
            .ToListAsync(cancellationToken);

        // Where each entry stands on the problems of its round, the write's own grades included
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext, members, [.. entries.Select(entry => entry.Entry)], cancellationToken);

        // The entries complete with a total, each with what its mail is written from
        return
        [
            .. entries
                .Select(entry =>
                {
                    // The entry's cells, one per problem of its round
                    var cells = entry.ProblemIds
                        .Select(problemId => gradings.Of(entry.Entry.Id, problemId).Cell)
                        .ToList();

                    // Something still waiting on the graders, nothing scored, or nowhere to write leaves it out
                    return cells is { IsComplete: true, Total: { } total } && entry.Email is { Length: > 0 } email
                        ? new CompletedEntry(
                            email,
                            entry.CountryCode,
                            entry.Username,
                            entry.CompetitionPath,
                            entry.SeasonStartYear,
                            total,
                            entry.Entry.ClosesAt
                                ?? throw new InvalidOperationException("A graded entry's group never closes."))
                        : null;
                })
                .OfType<CompletedEntry>(),
        ];
    }
}

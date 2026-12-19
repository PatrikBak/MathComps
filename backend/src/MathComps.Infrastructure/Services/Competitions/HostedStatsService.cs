using MathComps.Domain;
using MathComps.Domain.Contracts.Competitions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Organizations;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// Implements <see cref="IHostedStatsService"/> over the database, reading the entries of every finished group in
/// one pass and weighing them with the same grading and cell rules <see cref="HostedCompetitionService"/> builds a
/// competition's results rows from.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="members"><inheritdoc cref="HostedGrading.FindGradedEntryAsync" path="/param[@name='members']"/></param>
public sealed class HostedStatsService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IOrganizationMemberService members)
    : IHostedStatsService
{
    /// <inheritdoc/>
    public async Task<HostedStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The instant every group's close is judged at.
        var now = DateTimeOffset.UtcNow;

        // Every group somebody grades, newest first, with its rounds and each round's problems in the order the
        // competition sets them.
        var gradedGroups = await dbContext.HostedGroups
            .AsNoTracking()
            .Where(group => group.ClosesAt != null)
            .OrderByDescending(group => group.OpensAt)
            .Select(group => new
            {
                group.Slug,
                group.OpensAt,
                group.ClosesAt,
                group.ClockMinutes,
                Rounds = group.Rounds
                    .Select(round => new
                    {
                        round.Id,
                        ProblemIds = round.Problems
                            .OrderBy(problem => problem.Number)
                            .Select(problem => problem.Id)
                            .ToList(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        // The finished groups: the ones whose results are out to a reader who sat none of them.
        var finished = gradedGroups
            .Where(group => HostedEntryRules.AreResultsOut(
                group.ClosesAt, startedAt: null, finishedAt: null, group.ClockMinutes, now))
            .ToList();

        // Each round with the group it runs in.
        var roundOf = finished
            .SelectMany(group => group.Rounds.Select(round => (Group: group, Round: round)))
            .ToDictionary(pair => pair.Round.Id);

        // The finished rounds' ids.
        var roundIds = roundOf.Keys.ToList();

        // Every entry sat into those rounds.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => roundIds.Contains(entry.RoundId) && entry.StartedAt != null)
            .Select(entry => new { entry.Id, entry.UserId, entry.RoundId, entry.StartedAt, entry.FinishedAt })
            .ToListAsync(cancellationToken);

        // Where each entry anybody grades stands on each problem.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext,
            members,
            [
                .. entries.Select(entry => new HostedGrading.SpentEntry(
                    entry.Id,
                    entry.UserId,
                    entry.RoundId,
                    entry.StartedAt,
                    entry.FinishedAt,
                    roundOf[entry.RoundId].Group.ClosesAt,
                    roundOf[entry.RoundId].Group.ClockMinutes)),
            ],
            cancellationToken);

        // One row per entry the competitions' results list: those whose graded student held a conversation about a
        // problem inside their window.
        var rows = entries
            .Where(entry => gradings.HasSpoken(entry.Id))
            .Select(entry =>
            {
                // The group and round the entry was spent into.
                var (group, round) = roundOf[entry.RoundId];

                // The student, the group and its school year, and the entry's cells.
                return new
                {
                    entry.UserId,
                    GroupSlug = group.Slug,
                    StartYear = SchoolYear.StartYearOf(group.OpensAt),
                    Cells = gradings.CellsOf(entry.Id, round.ProblemIds),
                };
            })
            .ToList();

        // The rows of each school year.
        var rowsOfYear = rows.ToLookup(row => row.StartYear);

        // Every school year holding a finished group, the newest first, with who talked and how many problems.
        var schoolYears = finished
            .Select(group => SchoolYear.StartYearOf(group.OpensAt))
            .Distinct()
            .OrderDescending()
            .Select(startYear => new SchoolYearStatsDto(
                startYear,
                rowsOfYear[startYear].Select(row => row.UserId).Distinct().Count(),
                rowsOfYear[startYear].Sum(row => row.Cells.ProblemsWrittenAbout)))
            .ToList();

        // The slugs of the groups with a row whose graders are not done.
        var slugsBeingMarked = rows
            .Where(row => !row.Cells.IsComplete)
            .Select(row => row.GroupSlug)
            .ToHashSet();

        // The stats, the groups still being marked in the order the finished ones stand.
        return new HostedStatsDto(
            schoolYears,
            [.. finished.Select(group => group.Slug).Where(slugsBeingMarked.Contains)]);
    }
}

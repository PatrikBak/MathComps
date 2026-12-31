using MathComps.Domain;
using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.Contracts.Users;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Mail;
using MathComps.Infrastructure.Services.Organizations;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Shared.Extensions;
using Microsoft.EntityFrameworkCore;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// Implements <see cref="IAdminGradingService"/> over the database.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="localization">The source of the taxonomy that names the nodes a group's rounds run under.</param>
/// <param name="members"><inheritdoc cref="HostedGrading.FindGradedEntryAsync" path="/param[@name='members']"/></param>
/// <param name="noteWindow"><inheritdoc cref="IHostedNoteWindow" path="/summary"/></param>
/// <param name="resultsMailWriter">Writes the mail telling a student their graders are done with a round.</param>
public class AdminGradingService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IMetadataLocalizationService localization,
    IOrganizationMemberService members,
    IHostedNoteWindow noteWindow,
    IResultsMailWriter resultsMailWriter) : IAdminGradingService
{
    /// <inheritdoc/>
    public async Task<GradingBoardDto> GetBoardAsync(
        Guid readerId, string groupSlug, CancellationToken cancellationToken = default)
    {
        // This read's own context, since reading a board is a unit of work in itself.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The group with its rounds and their problems in order, if it is one that grades anybody.
        var group = await dbContext.HostedGroups
            .AsNoTracking()
            .Where(candidate => candidate.Slug == groupSlug && candidate.ClosesAt != null)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.OpensAt,
                // Set on every group that grades anybody, which is the only kind the filter lets through.
                ClosesAt = candidate.ClosesAt!.Value,
                candidate.ClockMinutes,
                Rounds = candidate.Rounds
                    .OrderBy(round => round.Competition.SortPath)
                    .Select(round => new
                    {
                        round.Id,
                        CompetitionPath = round.Competition.Path,
                        Problems = round.Problems
                            .OrderBy(problem => problem.Number)
                            .Select(problem => new GradingProblemDto(problem.Id, problem.Slug, problem.Number))
                            .ToList(),
                    })
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new HostedGroupNotFoundException();

        // Every entry the students sat in the group's rounds, the only kind anybody grades, by username, and by
        // account among those with none.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => entry.Round.HostedGroupId == group.Id && entry.StartedAt != null)
            .OrderBy(entry => entry.User.IsDeleted ? null : entry.User.Username)
            .ThenBy(entry => entry.UserId)
            .Select(entry => new
            {
                entry.Id,
                entry.RoundId,
                // Set on every sat entry, which is the only kind the filter lets through.
                StartedAt = entry.StartedAt!.Value,
                entry.FinishedAt,
                User = new UserIdentityDto(
                    entry.User.Id, entry.User.IsDeleted ? null : entry.User.Username, entry.User.Email),
                // A deleted account's country stays off its row.
                CountryCode = entry.User.IsDeleted ? null : entry.User.CountryCode,
                entry.User.GraduationYear,
                entry.User.HasLeftHighSchool,
            })
            .ToListAsync(cancellationToken);

        // Where every entry anybody grades stands on each problem of its round, and how far into its clock its
        // student last wrote about each.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext,
            members,
            [
                .. entries.Select(entry => new HostedGrading.SpentEntry(
                    entry.Id,
                    entry.User.Id,
                    entry.RoundId,
                    entry.StartedAt,
                    entry.FinishedAt,
                    group.ClosesAt,
                    group.ClockMinutes)),
            ],
            cancellationToken);

        // The graded entries with a counted conversation about any problem of their round, by username.
        var spoken = entries.Where(entry => gradings.HasSpoken(entry.Id)).ToList();

        // The spoken entries' ids.
        List<Guid> spokenIds = [.. spoken.Select(entry => entry.Id)];

        // The spoken entries' grades, everything the graders wrote included.
        var grades = await HostedGrading.ReadCurrentGradesAsync(dbContext, spokenIds, cancellationToken);

        // The claims on the spoken entries' grades, the reader's own told apart.
        var claims = await ReadClaimsAsync(dbContext, readerId, spokenIds, cancellationToken);

        // The taxonomy as it stands, which names the group's node.
        var registry = await localization.ReadRegistryAsync(cancellationToken);

        // The board: which group it is and the terms its entries run on, then one competition per round.
        return new GradingBoardDto(
            HostedGroupName.Of(registry, group.Rounds.FirstOrDefault()?.CompetitionPath),
            group.OpensAt,
            group.ClosesAt,
            group.ClockMinutes,
            [
                .. group.Rounds.Select(round =>
                {
                    // The round's entries among them.
                    var roundEntries = spoken.Where(entry => entry.RoundId == round.Id).ToList();

                    // The competition.
                    return new GradingCompetitionDto(
                        round.Id,
                        // The level, or none for a group's sole competition, the only kind declared without one
                        HostedTaxonomy.CategoryOf(round.CompetitionPath),
                        round.Problems,
                        // The round's entrants who spoke while their entry counted, each with where they compete
                        // from, where they were in school when the group opened, when their clock started, when
                        // they handed in, when their notes close, and how far into the clock they last wrote about
                        // each problem, summed.
                        [
                            .. roundEntries.Select(entry => new GradingEntrantDto(
                                entry.User,
                                entry.CountryCode,
                                SchoolYear.GradeAt(entry.GraduationYear, entry.HasLeftHighSchool, group.OpensAt),
                                entry.StartedAt,
                                entry.FinishedAt,
                                noteWindow.ClosesAt(
                                    HostedEntryRules.EndedAt(entry.StartedAt, entry.FinishedAt, group.ClockMinutes)),
                                gradings.FinishedAfter(entry.Id).TotalSeconds)),
                        ],
                        // Every entrant who spoke, on every problem: their conversations about it, and the grade with
                        // whoever holds the claim on it.
                        [
                            .. roundEntries.SelectMany(entry => round.Problems.Select(problem => new GradeSummaryDto(
                                entry.User.Id,
                                problem.Id,
                                gradings.Of(entry.Id, problem.Id).Conversations,
                                CellOf(
                                    grades.GetValueOrDefault((entry.Id, problem.Id)) ?? new OpenGradeDto(null),
                                    claims.GetValueOrDefault((entry.Id, problem.Id)))))),
                        ]);
                }),
            ]);
    }

    /// <inheritdoc/>
    public async Task<GradeStandingDto> UpdateGradeAsync(
        Guid graderId,
        Guid problemId,
        Guid userId,
        UpdateGradeRequest change,
        CancellationToken cancellationToken = default)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The entry the grade belongs to, refused where there is nothing to grade.
        var entry = await HostedGrading.FindGradableEntryAsync(
                dbContext, members, problemId, userId, cancellationToken)
            ?? throw new HostedGradeTargetException();

        // One transaction for the read and the write, so the lock below spans both.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the entry, so changes to its grades land one after another. Without it, two changes sent together
        // would each read the grade before the other's write and the later row would drop the earlier change.
        await HostedGrading.LockEntriesAsync(dbContext, [entry.Id], cancellationToken);

        // Where the grade stands now that nobody else can move it.
        var current = await HostedGrading.ReadCurrentGradeAsync(dbContext, entry.Id, problemId, cancellationToken);

        // The standing grade in the shape a change applies to, blank where nobody has graded yet.
        var before = current.State;

        // What the change leaves.
        var after = GradeChanges.Apply(before, change);

        // Nothing moved, so there is nothing to record. The transaction rolls back on its way out, having only read.
        if (after == before)
            return current;

        // The present, to the microsecond the database keeps.
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        // Made final while the student can still add to the entry, which is refused.
        if (after.IsFinal && !before.IsFinal && noteWindow.ClosesAt(entry.Window.EndedAt) > now)
            throw new HostedGradeNotesOpenException();

        // The new version.
        dbContext.HostedGrades.Add(new HostedGrade
        {
            EntryId = entry.Id,
            ProblemId = problemId,
            Mark = after.Mark,
            Help = after.Help,
            InternalComment = after.InternalComment,
            IsFinal = after.IsFinal,
            AuthorId = graderId,
            CreatedAt = GradeChanges.NextVersionAt(current, now),
        });

        // Write the version.
        await dbContext.SaveChangesAsync(cancellationToken);

        // A grade going final ends any claim on it, and may be the last the graders owed the student, whose mail then
        // goes with it.
        if (!before.IsFinal && after.IsFinal)
        {
            // A final grade is nobody's to claim, so any claim on it goes.
            await dbContext.HostedGradeClaims
                .Where(claim => claim.EntryId == entry.Id && claim.ProblemId == problemId)
                .ExecuteDeleteAsync(cancellationToken);

            // The mail, if the entry is now complete.
            await QueueResultsMailsAsync(dbContext, [entry.Id], now, cancellationToken);

            // Write the mail.
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        // Land the version and release the entry to the next change.
        await transaction.CommitAsync(cancellationToken);

        // Hand back where the grade now stands, byline included.
        return await HostedGrading.ReadCurrentGradeAsync(dbContext, entry.Id, problemId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StudentGradeDto>> FinalizeGradesAsync(
        Guid graderId,
        Guid problemId,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The entries the listed students sat in the round the problem belongs to, the only kind anybody grades, each
        // with its student, when its clock started, when it was handed in, and how long its clock runs.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => userIds.Contains(entry.UserId)
                && entry.StartedAt != null
                && entry.Round.Problems.Any(problem => problem.Id == problemId))
            .Select(entry => new
            {
                entry.Id,
                entry.UserId,
                // Set on every sat entry, which is the only kind the filter lets through.
                StartedAt = entry.StartedAt!.Value,
                entry.FinishedAt,
                // Set on every entry's round, since only a hosted round takes entries.
                entry.Round.HostedGroup!.ClockMinutes,
            })
            .ToListAsync(cancellationToken);

        // Nobody listed sat the round, so nobody holds a grade on the problem.
        if (entries.Count == 0)
            return [];

        // Each entry's student.
        var studentByEntry = entries.ToDictionary(entry => entry.Id, entry => entry.UserId);

        // The entries' ids.
        Guid[] entryIds = [.. studentByEntry.Keys];

        // One transaction for the read and the write, so the lock below spans both.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the entries, as a change to one of their grades does, so such a change lands wholly before or after.
        await HostedGrading.LockEntriesAsync(dbContext, entryIds, cancellationToken);

        // Where their grades stand now that nobody else can move them.
        var current = await HostedGrading.ReadCurrentGradesAsync(dbContext, entryIds, cancellationToken);

        // The present, to the microsecond the database keeps.
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        // The entries whose notes have closed, so their students can no longer add to them.
        var closedEntryIds = entries
            .Where(entry =>
                noteWindow.ClosesAt(HostedEntryRules.EndedAt(entry.StartedAt, entry.FinishedAt, entry.ClockMinutes))
                <= now)
            .Select(entry => entry.Id)
            .ToHashSet();

        // Every grade on the problem that belongs to an entry whose notes have closed, carries a mark and is not final
        // yet, with what it holds.
        var finalizing = current
            .Where(grade => grade.Key.ProblemId == problemId && closedEntryIds.Contains(grade.Key.EntryId))
            .Select(grade => (grade.Key.EntryId, Standing: grade.Value, grade.Value.State))
            .Where(grade => grade.State is { Mark: not null, IsFinal: false })
            .ToList();

        // A final version of each of those grades, otherwise as it stands.
        dbContext.HostedGrades.AddRange(finalizing.Select(grade => new HostedGrade
        {
            EntryId = grade.EntryId,
            ProblemId = problemId,
            Mark = grade.State.Mark,
            Help = grade.State.Help,
            InternalComment = grade.State.InternalComment,
            IsFinal = true,
            AuthorId = graderId,
            CreatedAt = GradeChanges.NextVersionAt(grade.Standing, now),
        }));

        // Write the versions.
        await dbContext.SaveChangesAsync(cancellationToken);

        // The entries those final versions went to.
        List<Guid> finalizedEntryIds = [.. finalizing.Select(grade => grade.EntryId)];

        // A final grade is nobody's to claim, so every claim on those grades goes.
        await dbContext.HostedGradeClaims
            .Where(claim => claim.ProblemId == problemId && finalizedEntryIds.Contains(claim.EntryId))
            .ExecuteDeleteAsync(cancellationToken);

        // The results mail of each entry those final versions completed.
        await QueueResultsMailsAsync(dbContext, finalizedEntryIds, now, cancellationToken);

        // Write the mails.
        await dbContext.SaveChangesAsync(cancellationToken);

        // Land them and release the entries.
        await transaction.CommitAsync(cancellationToken);

        // Where the entries' grades stand now.
        var after = await HostedGrading.ReadCurrentGradesAsync(dbContext, entryIds, cancellationToken);

        // Those on the problem, each named by its student.
        return
        [
            .. after
                .Where(grade => grade.Key.ProblemId == problemId)
                .Select(grade => new StudentGradeDto(studentByEntry[grade.Key.EntryId], grade.Value)),
        ];
    }

    /// <inheritdoc/>
    public async Task ClaimAsync(
        Guid graderId, Guid problemId, Guid userId, CancellationToken cancellationToken = default)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The entry the grade belongs to, refused where there is nothing to grade.
        var entry = await HostedGrading.FindGradableEntryAsync(
                dbContext, members, problemId, userId, cancellationToken)
            ?? throw new HostedGradeTargetException();

        // One transaction for the check and the write, so the lock below spans both.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the entry against changes to its grades. A change making this grade final then lands wholly before the
        // check below, or after the claim, which it then ends.
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM hosted_entries WHERE id = {entry.Id} FOR SHARE", cancellationToken);

        // A final grade is nobody's to claim.
        if ((await HostedGrading.ReadCurrentGradeAsync(dbContext, entry.Id, problemId, cancellationToken)).IsFinal)
            throw new HostedGradeClaimFinalException();

        // The claim, written where nobody holds one and rewritten as it stands where the grader already does. In one
        // statement, so when two graders claim at once, the one the database serves second finds the other's claim.
        var written = await dbContext.HostedGradeClaims
            .Upsert(new HostedGradeClaim { EntryId = entry.Id, ProblemId = problemId, GraderId = graderId })
            .On(claim => new { claim.EntryId, claim.ProblemId })
            .UpdateIf((stored, sent) => stored.GraderId == sent.GraderId)
            .RunAsync(cancellationToken);

        // Nothing written means another grader holds the claim.
        if (written == 0)
            throw new HostedGradeClaimedException();

        // Land the claim and release the entry.
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ReleaseAsync(
        Guid graderId, Guid problemId, Guid userId, CancellationToken cancellationToken = default)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The claim on the entrant's grade on the problem.
        var claims = dbContext.HostedGradeClaims
            .Where(claim => claim.ProblemId == problemId && claim.Entry.UserId == userId);

        // Let go of the grader's own claim, if they hold it.
        var deleted = await claims
            .Where(claim => claim.GraderId == graderId)
            .ExecuteDeleteAsync(cancellationToken);

        // Another grader holding the claim refuses the release, while nobody holding it leaves nothing to do.
        if (deleted == 0 && await claims.AnyAsync(cancellationToken))
            throw new HostedGradeClaimedException();
    }

    /// <inheritdoc/>
    public async Task MarkSchemeSeenAsync(
        Guid graderId,
        Guid problemId,
        DateTimeOffset schemeSince,
        DateTimeOffset newerSchemeSince,
        CancellationToken cancellationToken = default)
    {
        // This write's own context.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The mark, left as it stands where the grader already holds it.
        await dbContext.GradeSchemeSeenMarks
            .Upsert(new GradeSchemeSeenMark
            {
                GraderId = graderId,
                ProblemId = problemId,
                // The database takes an instant only at no offset.
                SchemeSince = schemeSince.ToUniversalTime(),
                NewerSchemeSince = newerSchemeSince.ToUniversalTime(),
            })
            .On(mark => new { mark.GraderId, mark.ProblemId, mark.SchemeSince, mark.NewerSchemeSince })
            .NoUpdate()
            .RunAsync(cancellationToken);
    }

    /// <summary>
    /// Reads the claims on the grades of entries, the reader's own told apart.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="readerId">The grader reading the claims.</param>
    /// <param name="entryIds">The entries whose grades the claims are on.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Each claim, by entry and problem, where a grader holds one.</returns>
    private static async Task<Dictionary<(Guid EntryId, Guid ProblemId), GradeClaimDto>> ReadClaimsAsync(
        MathCompsDbContext dbContext,
        Guid readerId,
        List<Guid> entryIds,
        CancellationToken cancellationToken)
    {
        // The claims on the entries' grades, each with its holder named.
        var claims = await dbContext.HostedGradeClaims
            .AsNoTracking()
            .Where(claim => entryIds.Contains(claim.EntryId))
            .Select(claim => new
            {
                claim.EntryId,
                claim.ProblemId,
                Holder = new UserIdentityDto(
                    claim.Grader.Id, claim.Grader.IsDeleted ? null : claim.Grader.Username, claim.Grader.Email),
            })
            .ToListAsync(cancellationToken);

        // Each by its grade, telling whether the reader holds it.
        return claims.ToDictionary(
            claim => (claim.EntryId, claim.ProblemId),
            claim => new GradeClaimDto(claim.Holder, claim.Holder.Id == readerId));
    }

    /// <summary>
    /// Queues the results mail of each entry a write has just left complete, to be saved with the rest of the write.
    /// </summary>
    /// <param name="dbContext">The write's context, its new grades saved in its transaction.</param>
    /// <param name="finalizedEntryIds">
    /// The entries the write has made a grade final in, which were incomplete before it.
    /// </param>
    /// <param name="now">The instant of the write.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    private async Task QueueResultsMailsAsync(
        MathCompsDbContext dbContext,
        IReadOnlyCollection<Guid> finalizedEntryIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // The entries the write left complete.
        var completed = await CompletedEntries.ReadAsync(dbContext, members, finalizedEntryIds, cancellationToken);

        // Each student's mail, waiting to be saved with the write.
        foreach (var entry in completed)
            OutgoingMails.Queue(
                dbContext, entry.Email, await resultsMailWriter.WriteAsync(entry, now, cancellationToken), now);
    }

    /// <summary>
    /// Builds the board's cell for one grade, dropping the claim from a final one.
    /// </summary>
    /// <param name="standing">Where the grade stands.</param>
    /// <param name="claim"><inheritdoc cref="OpenGradeCellDto" path="/param[@name='Claim']"/></param>
    /// <returns>The cell.</returns>
    private static GradeCellDto CellOf(GradeStandingDto standing, GradeClaimDto? claim) => standing switch
    {
        // Open, carrying the claim on it, if any
        OpenGradeDto open => new OpenGradeCellDto(open.Grade, claim),

        // Final, which nobody holds
        FinalGradeDto final => new FinalGradeCellDto(final.Grade),

        // An unhandled standing is a wiring bug.
        _ => throw new ArgumentOutOfRangeException(nameof(standing), standing, "Unknown grade standing."),
    };
}

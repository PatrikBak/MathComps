using System.Diagnostics;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Ai;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Defense.Content;
using MathComps.Infrastructure.Services.Defense.Engine;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Organizations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.Defense;

/// <summary>
/// Implements <see cref="IDefenseSessionService"/> over the database and the examiner engine. A turn checks its
/// inputs and stamps the student's message before it takes the user's serialization gate: the gate can keep the
/// message waiting while the examiner answers another of their conversations, and a hosted competition counts what
/// they wrote by when they wrote it. Under the gate it weighs the message and spend caps, runs the engine (no DB work
/// while it runs), and persists the turns and one <see cref="DefenseSpend"/> row from the turn's cost — the gate held
/// throughout so a user's concurrent turns can't each clear the spend check against the same pre-write total. Once
/// the engine has answered, those writes run to the end whatever the client does: its calls are paid for by then, so
/// an abort must not lose the turn.
/// </summary>
/// <param name="targetGuard">Says whether a student may argue what the target names.</param>
/// <param name="contentResolver">Looks up what a new session's examiner is told about the problem.</param>
/// <param name="examinerConfigSnapshotProvider">The examiner engine's config snapshot, stamped onto each new
/// session.</param>
/// <param name="turnGate">Serializes a single user's turns.</param>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="examiner">The engine that produces the examiner's reply.</param>
/// <param name="localization">The source of the taxonomy that names the competition a problem is listed under.</param>
/// <param name="members">Reads when a student started preparing the competitions.</param>
/// <param name="photoFiles">The files of the photos a message was sent with: the links to them and to the drawings cut
/// out of them, and those drawings read back.</param>
/// <param name="defenseLimits">The caps on a defense.</param>
public class DefenseSessionService(
    IDefenseTargetGuard targetGuard,
    IDefenseContentResolver<DefenseTarget> contentResolver,
    IExaminerConfigSnapshotProvider examinerConfigSnapshotProvider,
    IDefenseUserTurnGate turnGate,
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IExaminer examiner,
    IMetadataLocalizationService localization,
    IOrganizationMemberService members,
    IDefensePhotoFiles photoFiles,
    IOptions<DefenseLimits> defenseLimits)
    : IDefenseSessionService
{
    /// <summary>
    /// The caps on a defense.
    /// </summary>
    private readonly DefenseLimits _limits = defenseLimits.Value;

    /// <summary>
    /// The examiner's config snapshot, ready to stamp onto each new session.
    /// </summary>
    private readonly string _examinerConfigJson = examinerConfigSnapshotProvider.Json;

    /// <inheritdoc/>
    public async Task<DefenseSessionDto> StartAsync(
        Guid userId, DefenseSessionStart start, CancellationToken cancellationToken = default)
    {
        // The moment the student sent this, taken on arrival, before anything below can keep it waiting. One
        // timestamp for the session and its seed turns.
        var seededAt = DateTimeOffset.UtcNow;

        // What the student defends must be named; a start that names nothing is a bad request, not a server fault.
        DefenseInputs.EnsureTargetPresent(start.Request.Target);

        // What the student's first message says, the site's own line when they asked for a hint. A click carrying text
        // or photos, and a typed message that is blank, are refused.
        var content = DefenseInputs.ResolveMessageText(
            start.Request.Content, start.Request.PhotoIds, start.Request.IsHintClick, start.Language);

        // Bound the student's message before doing anything with it.
        DefenseInputs.EnsureWithinLength(content, _limits.MaxCandidateChars);

        // Cap the photos the message carries.
        DefenseInputs.EnsureWithinPhotoCap(start.Request.PhotoIds, _limits.MaxPhotosPerMessage);

        // Whether this student may argue the target at all, settled before the content is so much as read: an
        // embargoed statement and its reference both ride back in the answer.
        await targetGuard.EnsureCanDefendAsync(userId, start.Request.Target, cancellationToken);

        // Whether the student is competing on the target as they send this.
        var isCompeting = await targetGuard.IsCompetingAsync(userId, start.Request.Target, cancellationToken);

        // The problem itself comes from the site's own content, so a caller can only choose which problem to
        // defend, never what the examiner is told about it. A target naming content nothing is published for is a
        // 404 rather than a rejected input: the request was well formed, the content just isn't there.
        var problem = await contentResolver.ResolveAsync(start.Request.Target, start.Language, cancellationToken)
            ?? throw new DefenseContentNotFoundException();

        // Fold the author's hints into the reference so the examiner reads them as staged, earned-only help.
        var reference = DefenseReferenceBuilder.BuildReference(problem);

        // The examiner's own greeting in the student's language, from the site's copy so nothing a client sends
        // enters the transcript in her voice.
        var opener = IDefenseSessionService.Opener(start.Language);

        // Serialize this user's turns for the rest of the operation, so concurrent starts each see the other's spend.
        using var turnLock = await turnGate.AcquireAsync(userId, cancellationToken);

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Refuse the turn if the user is already over their spend ceiling, unless they are competing. Nothing weighs
        // the message cap here: a start writes exactly one message and the cap admits at least one.
        if (!isCompeting)
            await DefenseSpendLedger.EnsureUnderCeilingAsync(
                dbContext, userId, _limits.DailySpendCeilingPerUser, cancellationToken);

        // The entry the student is graded on for the target, if anybody grades them on it. Read before anything
        // is written, so a read that fails leaves nothing saved.
        var gradedEntry = await FindGradedEntryAsync(dbContext, userId, start.Request.Target, cancellationToken);

        // A fresh session holding the problem and its reference for this and later turns.
        var session = new DefenseSession
        {
            UserId = userId,
            TargetKind = DefenseTargets.KindOf(start.Request.Target),
            ProblemStatement = problem.Statement,
            ProblemReference = reference,
            ExaminerConfig = _examinerConfigJson,
            CreatedAt = seededAt,
        };

        // Seed the examiner's opener, a canned greeting rather than an LLM turn.
        AppendTurn(session, TranscriptRole.Examiner, opener, seededAt);

        // The photos the first message carries, refused before the engine spends anything on it.
        var photos = await LoadUnsentPhotosAsync(dbContext, userId, start.Request.PhotoIds, cancellationToken);

        // Seed the student's first message, marked when it is a hint click.
        var opening = AppendTurn(
            session, TranscriptRole.Candidate, content, seededAt, isHintClick: start.Request.IsHintClick);

        // Attach the photos to the student's message.
        AttachPhotos(opening, photos);

        // Run the engine over the seed and stage its reply and spend row.
        await RunExaminerAndStageAsync(dbContext, session, userId, !isCompeting, cancellationToken);

        // Track the new session.
        dbContext.DefenseSessions.Add(session);

        // And the row saying what it defends, which is one row of one table either way, past any client abort.
        await DefenseTargets.AddRowAsync(dbContext, session.Id, start.Request.Target, CancellationToken.None);

        // Persist the session, its turns, its target, and the spend row in one write, past any client abort.
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Whether her reply already ended the conversation, read past any client abort like the write it follows.
        var endedByExaminer = await IsEndedByExaminerAsync(dbContext, session.Id, CancellationToken.None);

        // Hand back the full conversation, argued against the statement the problem has this instant.
        return ToSessionDto(session, start.Request.Target, hasOlderStatement: false, gradedEntry, endedByExaminer);
    }

    /// <inheritdoc/>
    public async Task<DefenseSessionDto> ContinueAsync(
        Guid userId,
        Guid sessionId,
        ContinueDefenseRequest request,
        Language language,
        CancellationToken cancellationToken = default)
    {
        // What the message says, the site's own line when the student asked for a hint. A click carrying text or
        // photos, and a typed message that is blank, are refused before anything else.
        var content = DefenseInputs.ResolveMessageText(
            request.Content, request.PhotoIds, request.IsHintClick, language);

        // Bound the message before doing anything with it.
        DefenseInputs.EnsureWithinLength(content, _limits.MaxCandidateChars);

        // Cap the photos the message carries.
        DefenseInputs.EnsureWithinPhotoCap(request.PhotoIds, _limits.MaxPhotosPerMessage);

        // The moment the student sent this, taken before the gate below can keep it waiting.
        var sentAt = DateTimeOffset.UtcNow;

        // Serialize this user's turns for the rest of the operation, so concurrent continues can't both clear the
        // message cap and spend check against the same pre-write state.
        using var turnLock = await turnGate.AcquireAsync(userId, cancellationToken);

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The session with its turns, the photos they were sent with and the drawings cut out of them (tracked, for
        // the append below), the student's answer for it and how they judged its replies, and the columns of
        // every target arm, of which the session's kind says which are filled. Split, because turns and reports are
        // each a collection off one row: joined in a single query the database would return every pairing of them,
        // each repeating the session's statement, reference, and settings snapshot. Another user's session never
        // comes back from it, and a missing one reads the same.
        var loaded = await dbContext.DefenseSessions
            .Include(defenseSession => defenseSession.Turns)
            .ThenInclude(turn => turn.Photos)
            .ThenInclude(photo => photo.Crops)
            .Include(defenseSession => defenseSession.Feedback)
            .Include(defenseSession => defenseSession.Reports)
            .AsSplitQuery()
            .Where(DefenseSessionWrites.IsOwnedBy(userId, sessionId))
            .Select(defenseSession => new
            {
                Session = defenseSession,
                HandoutContentId = (string?)defenseSession.EnvironmentTarget!.HandoutEnvironment.Handout.ContentId,
                EnvironmentId = (string?)defenseSession.EnvironmentTarget.HandoutEnvironment.ContentId,
                ProblemId = (Guid?)defenseSession.ProblemTarget!.ProblemId,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DefenseSessionNotFoundException();

        // The tracked session the rest of this method appends to and saves.
        var session = loaded.Session;

        // Count the student's messages so far.
        var studentMessages = session.Turns.Count(turn => turn.Role == TranscriptRole.Candidate);

        // Refuse once the conversation has grown to its message cap.
        if (studentMessages >= _limits.MaxMessagesPerDefense)
            throw new DefenseMessageLimitException();

        // What the session defends, from the columns naming it.
        var target = DefenseTargets.FromColumns(
            session.TargetKind, loaded.HandoutContentId, loaded.EnvironmentId, loaded.ProblemId);

        // Whether the student may still argue the target, which they may have lost since the conversation started.
        await targetGuard.EnsureCanDefendAsync(userId, target, cancellationToken);

        // Whether the student is competing on the target right now.
        var isCompeting = await targetGuard.IsCompetingAsync(userId, target, cancellationToken);

        // Refuse the turn if the user is already over their spend ceiling, unless they are competing.
        if (!isCompeting)
            await DefenseSpendLedger.EnsureUnderCeilingAsync(
                dbContext, userId, _limits.DailySpendCeilingPerUser, cancellationToken);

        // Every statement the target has now, in any language. Read before the turn is written, so a source that
        // cannot be read leaves nothing saved.
        var statements = await contentResolver.ResolveStatementsAsync(target, cancellationToken);

        // The entry the student is graded on for the target, if anybody grades them on it. Read before the turn is
        // written, so a read that fails leaves nothing saved.
        var gradedEntry = await FindGradedEntryAsync(dbContext, userId, target, cancellationToken);

        // The photos the message carries, refused before the engine spends anything on it.
        var photos = await LoadUnsentPhotosAsync(dbContext, userId, request.PhotoIds, cancellationToken);

        // When the student sent the message, or the stamp of a reply in this same conversation that landed while it
        // waited, if that is later: the message goes in below that reply, and the stamps keep to turn order.
        var stampedAt = session.Turns.Select(turn => turn.CreatedAt).Append(sentAt).Max();

        // Whether the message asks for a hint that was on offer. Once her last reply has ended the conversation no
        // hint is on offer, so a click then goes in as the plain message its text says.
        var asksForHint = request.IsHintClick
            && !await IsEndedByExaminerAsync(dbContext, sessionId, cancellationToken);

        // Append the student's message, marked when it asks for a hint.
        var message = AppendTurn(session, TranscriptRole.Candidate, content, stampedAt, isHintClick: asksForHint);

        // Attach the photos to the student's message.
        AttachPhotos(message, photos);

        // Run the engine over the whole conversation and stage its reply and spend row.
        await RunExaminerAndStageAsync(dbContext, session, userId, !isCompeting, cancellationToken);

        // Persist the appended turns and the spend row in one write, past any client abort.
        await dbContext.SaveChangesAsync(CancellationToken.None);

        // Whether her reply ended the conversation, read past any client abort like the write it follows.
        var endedByExaminer = await IsEndedByExaminerAsync(dbContext, session.Id, CancellationToken.None);

        // Hand back the grown conversation, flagged when no language still has its statement.
        return ToSessionDto(
            session, target, !statements.Values.Contains(session.ProblemStatement), gradedEntry, endedByExaminer);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DefenseSessionDto>> ListAsync(
        Guid userId, DefenseTarget target, CancellationToken cancellationToken = default)
    {
        // Every statement the target has now, in any language.
        var statements = (await contentResolver.ResolveStatementsAsync(target, cancellationToken)).Values.ToList();

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The user's sessions against this target, most recently active first: when each started, its conversation
        // in order with the photos its messages went out with and the drawings cut out of them, the statement it is
        // argued against, the student's answer for it, and how they judged its replies. Split, so the turns
        // and the reports don't multiply out.
        var rows = await dbContext.DefenseSessions
            .Include(session => session.Turns)
            .ThenInclude(turn => turn.Photos)
            .ThenInclude(photo => photo.Crops)
            .AsNoTracking()
            .AsSplitQuery()
            .Where(session => session.UserId == userId)
            .Where(DefenseTargets.HeldAgainst(target))
            .OrderByDescending(session => session.Turns.Max(turn => turn.CreatedAt))
            // A tie goes to the session started later: ids are time-ordered v7 Guids.
            .ThenByDescending(session => session.Id)
            .Select(session => new
            {
                session.Id,
                session.CreatedAt,
                session.ProblemStatement,
                Turns = session.Turns
                    .OrderBy(turn => turn.Sequence)
                    .Select(turn => new DefenseTurnDto(
                        turn.Id,
                        turn.Role,
                        turn.Content,
                        turn.CreatedAt,
                        photoFiles.LinksFor(turn.Photos),
                        turn.IsHintClick))
                    .ToList(),
                Feedback = session.Feedback == null
                    ? null
                    : new DefenseFeedbackDto(session.Feedback.Outcome, session.Feedback.Comment),
                Reports = session.Reports
                    .Select(report => new DefenseTurnReportDto(report.TurnId, report.Categories, report.Comment))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        // The entry the student is graded on for the target, if anybody grades them on it.
        var gradedEntry = await FindGradedEntryAsync(dbContext, userId, target, cancellationToken);

        // The ids of the sessions listed.
        var sessionIds = rows.Select(row => row.Id).ToList();

        // The listed sessions the examiner's last reply ended.
        var endedIds = await dbContext.DefenseSessions
            .AsNoTracking()
            .Where(session => sessionIds.Contains(session.Id))
            .Where(DefenseSession.IsEndedByExaminer)
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);

        // Each session against the target the caller named, flagged when no language still has its statement, graded
        // when it started while the student's graded entry was counting, and each with what a hint does there now.
        return
        [
            .. rows.Select(row => new DefenseSessionDto(
                row.Id,
                target,
                row.ProblemStatement,
                !statements.Contains(row.ProblemStatement),
                row.Turns,
                row.Feedback,
                row.Reports,
                gradedEntry?.Window.Holds(row.CreatedAt) == true,
                HintFor(endedIds.Contains(row.Id), gradedEntry))),
        ];
    }

    /// <inheritdoc/>
    public async Task<bool> HintCostsPointsAsync(
        Guid userId, DefenseTarget target, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The entry the student is graded on for the target, if anybody grades them on it.
        var gradedEntry = await FindGradedEntryAsync(dbContext, userId, target, cancellationToken);

        // Whether what the student sends is graded right now.
        return CostsPointsNow(gradedEntry);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DefenseSessionListItemDto>> ListAllAsync(
        Guid userId, Language language, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The deleted proposals the filter below reads, and every entry the projection reads. Held as their own
        // values so the expression tree captures a set rather than the context around it, which the analyzer reads
        // as disposed by the time the tree runs.
        var deletedProposals = dbContext.Proposals.Where(proposal => proposal.DeletedAt != null);
        var allEntries = dbContext.HostedEntries;

        // The user's sessions, most recently active first, each with the columns of every target arm, the entry
        // the student spent into its problem's round and when it started, its statement, last activity, and the
        // student's most recent message.
        var rows = await dbContext.DefenseSessions
            .AsNoTracking()
            .Where(session => session.UserId == userId)
            // A session whose handout environment was dropped keeps its own row, and there is nothing left to
            // name it by, so it is left out rather than failing the whole list.
            .Where(session => session.EnvironmentTarget != null || session.ProblemTarget != null)
            // A session about a deleted proposal is left out too, the proposal being gone from everywhere the
            // reviewers read it.
            .Where(session => session.ProblemTarget == null
                || !deletedProposals.Any(proposal => proposal.ProblemId == session.ProblemTarget.ProblemId))
            .OrderByDescending(session => session.Turns.Max(turn => turn.CreatedAt))
            // A tie goes to the session started later: ids are time-ordered v7 Guids.
            .ThenByDescending(session => session.Id)
            .Select(session => new ListRow(
                session.Id,
                new NamedDefenseTargets.Columns(
                    session.EnvironmentTarget!.HandoutEnvironment.Handout.ContentId,
                    session.EnvironmentTarget!.HandoutEnvironment.ContentId,
                    session.ProblemTarget!.ProblemId,
                    session.ProblemTarget!.Problem.Slug,
                    session.ProblemTarget!.Problem.Number,
                    session.ProblemTarget!.Problem.Round.Competition.Path,
                    session.ProblemTarget!.Problem.Round.Season.EditionNumber,
                    session.ProblemTarget!.Problem.Round.Season.StartYear,
                    session.ProblemTarget!.Problem.Round.HostedGroupId),
                allEntries
                    // The student's entry into the round the problem is set in, while a hosted group runs it.
                    .Where(entry => entry.UserId == session.UserId
                        && entry.RoundId == session.ProblemTarget!.Problem.RoundId
                        && entry.Round.HostedGroupId != null)
                    .Select(entry => new HostedGrading.SpentEntry(
                        entry.Id,
                        entry.UserId,
                        entry.RoundId,
                        entry.StartedAt,
                        entry.FinishedAt,
                        entry.Round.HostedGroup!.ClosesAt,
                        entry.Round.HostedGroup.ClockMinutes))
                    .FirstOrDefault(),
                session.CreatedAt,
                session.ProblemStatement,
                session.Turns.Max(turn => turn.CreatedAt),
                session.Turns
                    .Where(turn => turn.Role == TranscriptRole.Candidate)
                    .OrderByDescending(turn => turn.Sequence)
                    .Select(turn => turn.Content)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);

        // The taxonomy as it stands, which names the competitions the problems come from.
        var registry = await localization.ReadRegistryAsync(cancellationToken);

        // The proposals among the sessions' problems.
        var proposals = await NamedDefenseTargets.LoadProposalsAsync(
            dbContext, rows.Select(row => row.Target), cancellationToken);

        // When the student started preparing the competitions, if they still do.
        var preparerSince = await members.GetMemberSinceAsync(userId, Organization.MathCompsSlug, cancellationToken);

        // Name each one.
        return
        [
            .. rows.Select(row => new DefenseSessionListItemDto(
                row.Id,
                NamedDefenseTargets.Build(registry, language, row.Target, proposals),
                row.Statement,
                row.LastActivityAt,
                row.LastStudentMessage,
                // Graded when it started while an entry somebody grades was counting.
                row.Entry is { } entry
                    && HostedGrading.GradedEntry.Of(entry, preparerSince)?.Window.Holds(row.StartedAt) == true)),
        ];
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        // Serialize against this user's turns: an in-flight continue builds its turn in memory and saves at the
        // very end, so without the gate a delete could remove the session first and turn that save into a
        // foreign-key failure.
        using var turnLock = await turnGate.AcquireAsync(userId, cancellationToken);

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // What the student argued where they are graded is not theirs to drop.
        await EnsureNotGradedAsync(dbContext, userId, sessionId, cancellationToken);

        // One transaction for freeing the photos and dropping the session, so a delete that fails leaves them sent.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Free the student's photos the conversation's messages went out with.
        await FreePhotosAsync(
            dbContext.DefensePhotos.Where(photo => photo.UserId == userId && photo.Turn!.SessionId == sessionId),
            cancellationToken);

        // Delete the session, filtering on the owner so another user's id can't reach it. The cascade drops its
        // turns and everything the student said about the conversation; the spend rows are independent and stay.
        var deleted = await dbContext.DefenseSessions
            .Where(DefenseSessionWrites.IsOwnedBy(userId, sessionId))
            .ExecuteDeleteAsync(cancellationToken);

        // Nothing deleted means the session is missing or someone else's, which read the same from here.
        if (deleted == 0)
            throw new DefenseSessionNotFoundException();

        // Commit the freed photos and the deletion as one.
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task RewindAsync(
        Guid userId, Guid sessionId, int keepThroughSequence, CancellationToken cancellationToken = default)
    {
        // Truncate the conversation, once it is settled that it is the caller's. The gate matters doubly here:
        // a continue builds its turn in memory and saves at the very end, so without it this delete could
        // interleave and leave the sequence non-contiguous.
        await DefenseSessionWrites.ToOwnedSessionAsync(
            dbContextFactory, turnGate, userId, sessionId, async dbContext =>
            {
                // A rewind of a graded conversation would quietly rewrite what the student argued under their
                // entry.
                await EnsureNotGradedAsync(dbContext, userId, sessionId, cancellationToken);

                // Who authored the turn to keep as the new last one.
                var keptRole =
                    await GetTurnRoleAsync(dbContext, sessionId, keepThroughSequence, cancellationToken);

                // The cut point must land on an existing examiner turn, so the rewound conversation awaits
                // the student.
                if (keptRole != TranscriptRole.Examiner)
                    throw new DefenseRewindTargetException();

                // One transaction for freeing the photos and dropping the tail, so a delete that fails leaves
                // them sent.
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                // Free the photos the dropped messages went out with.
                await FreePhotosAsync(
                    dbContext.DefensePhotos.Where(photo =>
                        photo.Turn!.SessionId == sessionId && photo.Turn.Sequence > keepThroughSequence),
                    cancellationToken);

                // Delete the tail in one statement: the doomed rows are never loaded, and the kept prefix stays
                // a contiguous 0..keepThroughSequence, so a later append can't collide with the
                // (session, sequence) index. Whatever the student held against the dropped replies goes with
                // them, by cascade.
                await dbContext.DefenseTurns
                    .Where(turn => turn.SessionId == sessionId && turn.Sequence > keepThroughSequence)
                    .ExecuteDeleteAsync(cancellationToken);

                // Commit the freed photos and the shorter conversation as one.
                await transaction.CommitAsync(cancellationToken);
            }, cancellationToken);
    }

    /// <summary>
    /// Loads the photos a message is sent with, in the order the student sent them. Each has to be one of the
    /// student's own that no message carries yet, named once.
    /// </summary>
    /// <param name="dbContext">The operation's database context, which tracks the photos for the save that sends
    /// them.</param>
    /// <param name="userId">The student sending the message.</param>
    /// <param name="photoIds">The photos the message carries, in page order, null when it carries none.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The photos with their drawings, in page order.</returns>
    /// <exception cref="DefensePhotoNotFoundException">Thrown when any photo named can't go out with the
    /// message.</exception>
    private static async Task<IReadOnlyList<DefensePhoto>> LoadUnsentPhotosAsync(
        MathCompsDbContext dbContext, Guid userId, IReadOnlyList<Guid>? photoIds,
        CancellationToken cancellationToken)
    {
        // A message sent as text alone carries none.
        if (photoIds is null or [])
            return [];

        // The ids the student named, in the order they sent them.
        List<Guid> ids = [.. photoIds];

        // The named photos of the student's that no message carries yet, with the drawings cut out of them.
        var photos = await dbContext.DefensePhotos
            .Include(photo => photo.Crops)
            .WhereUnsentOf(userId, ids)
            .ToListAsync(cancellationToken);

        // A photo that isn't there, is someone else's, already went out, or is named twice leaves the count short.
        if (photos.Count != ids.Count)
            throw new DefensePhotoNotFoundException();

        // Hand back the photos in the order the student sent them.
        return [.. photos.OrderBy(photo => ids.IndexOf(photo.Id))];
    }

    /// <summary>
    /// Frees photos from the messages they went out with, clearing their place too, so they can go out again.
    /// </summary>
    /// <param name="photos">The photos to free.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>A task that completes once the photos are freed.</returns>
    private static Task FreePhotosAsync(IQueryable<DefensePhoto> photos, CancellationToken cancellationToken) =>
        // Each photo loses its message and its place among that message's photos
        photos.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(photo => photo.TurnId, (Guid?)null)
                .SetProperty(photo => photo.Position, (int?)null),
            cancellationToken);

    /// <summary>
    /// Finds the entry a student is graded on for what a target names, which only a problem can have.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student.</param>
    /// <param name="target">What their conversations defend.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The entry and the window its conversations count in, or null when nobody grades them on it.</returns>
    private Task<HostedGrading.GradedEntry?> FindGradedEntryAsync(
        MathCompsDbContext dbContext, Guid userId, DefenseTarget target, CancellationToken cancellationToken) =>
        target switch
        {
            // A handout, argued under no entry at all.
            HandoutEnvironmentTarget => Task.FromResult<HostedGrading.GradedEntry?>(null),

            // A problem, graded where the student holds an entry somebody grades into its round.
            ProblemTarget problem =>
                HostedGrading.FindGradedEntryAsync(dbContext, members, problem.ProblemId, userId, cancellationToken),

            // A target nothing here knows, which is a bug rather than a bad request.
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown defense target."),
        };

    /// <summary>
    /// Says whether the examiner's last reply ended a session's conversation. Only the attempts stored for its turns
    /// record whether a reply closed it.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Whether the conversation ends on a reply of hers that closed it.</returns>
    private static Task<bool> IsEndedByExaminerAsync(
        MathCompsDbContext dbContext, Guid sessionId, CancellationToken cancellationToken) =>
        // Whether this session is one her last reply ended
        dbContext.DefenseSessions
            .Where(session => session.Id == sessionId)
            .Where(DefenseSession.IsEndedByExaminer)
            .AnyAsync(cancellationToken);

    /// <summary>
    /// Throws when the student is graded on the session, which may then be neither rewound nor deleted
    /// (<see cref="DefenseGradedSessionImmutableException"/>).
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The caller, so another user's session reads as missing rather than as refused.</param>
    /// <param name="sessionId">The session being acted on.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    private async Task EnsureNotGradedAsync(
        MathCompsDbContext dbContext, Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        // The caller's session: the problem it argues, null for a handout, and when it started. A session that
        // isn't theirs matches nothing and falls through to whatever the caller was doing, which answers
        // not-found on its own.
        var session = await dbContext.DefenseSessions
            .Where(DefenseSessionWrites.IsOwnedBy(userId, sessionId))
            .Select(candidate => new
            {
                ProblemId = (Guid?)candidate.ProblemTarget!.ProblemId,
                candidate.CreatedAt,
            })
            .FirstOrDefaultAsync(cancellationToken);

        // Missing, someone else's, or about a handout, none of which anybody grades.
        if (session?.ProblemId is not { } problemId)
            return;

        // The entry the student's grade on the problem belongs to, if anybody grades them on it.
        var entry =
            await HostedGrading.FindGradedEntryAsync(dbContext, members, problemId, userId, cancellationToken);

        // Refused when the conversation started while the student's graded entry was counting.
        if (entry?.Window.Holds(session.CreatedAt) == true)
            throw new DefenseGradedSessionImmutableException();
    }

    /// <summary>
    /// Reads who authored the turn at one sequence of a session.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="sessionId">The session the turn belongs to.</param>
    /// <param name="sequence">The turn's position in the conversation.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The turn's role, or null when the session holds no turn at that sequence.</returns>
    private static async Task<TranscriptRole?> GetTurnRoleAsync(
        MathCompsDbContext dbContext, Guid sessionId, int sequence, CancellationToken cancellationToken)
    {
        // The role of the turn at that point in the conversation, absent when nothing sits there.
        return await dbContext.DefenseTurns
            .Where(turn => turn.SessionId == sessionId && turn.Sequence == sequence)
            .Select(turn => (TranscriptRole?)turn.Role)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Runs the examiner over the session's current turns (which must end on a student turn), then stages its reply
    /// and the turn's spend row on the context. The caller's save writes them; this method does no database
    /// round-trip itself on the success path, so a slow turn doesn't hold a connection. If the client cancels the
    /// turn partway, it records what its model calls already cost to its own row, so an abort still lands on the
    /// day's ledger. Other failures propagate unrecorded: they're our fault, not the user's, and the
    /// process-wide spend tracker still sees their cost.
    /// </summary>
    /// <param name="dbContext">The operation's database context the spend row is staged on.</param>
    /// <param name="session">The session whose conversation to reply to.</param>
    /// <param name="userId">The user the spend is recorded against.</param>
    /// <param name="countsAgainstCeiling">
    /// <inheritdoc cref="DefenseSpend.CountsAgainstCeiling" path="/summary"/></param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    private async Task RunExaminerAndStageAsync(
        MathCompsDbContext dbContext, DefenseSession session, Guid userId, bool countsAgainstCeiling,
        CancellationToken cancellationToken)
    {
        // Build the engine's transcript from the stored turns, with the drawings cut out of their photos.
        var transcript = await BuildTranscriptAsync(session.Turns, cancellationToken);

        // Time the engine run, the turn's dominant latency.
        var stopwatch = Stopwatch.StartNew();

        // The turn's running spend, folded per model call so its partial total survives a cancel before the
        // examiner returns.
        var usage = new ModelUsageAccumulator();

        // Produce and stage the reply; a client abort mid-turn is caught below.
        try
        {
            // Run the loop to produce the examiner's reply.
            var outcome = await examiner.NextReplyAsync(
                new ExaminerInput(session.ProblemStatement, session.ProblemReference, transcript), usage,
                cancellationToken);

            // Stop the clock before the follow-up bookkeeping.
            stopwatch.Stop();

            // One timestamp for the reply turn and its spend row.
            var repliedAt = DateTimeOffset.UtcNow;

            // Append the examiner's reply as the next turn.
            var turn = AppendTurn(session, TranscriptRole.Examiner, outcome.Shipped.Reply, repliedAt);

            // Hang every draft it went through off that turn, so what the guards rejected is readable beside what
            // shipped. The caller's save writes them along with the turn.
            turn.Attempts = BuildAttempts(session.Id, turn.Id, outcome, repliedAt);

            // Record what the turn spent and how long it ran, independent of the session so it survives a delete.
            DefenseSpendLedger.RecordTurn(
                dbContext, userId, outcome.Usage, (int)stopwatch.ElapsedMilliseconds, outcome.Revisions,
                countsAgainstCeiling, repliedAt);
        }
        // Only our own token firing is a client abort. Every other failure is our fault, not the user's, so it
        // propagates unrecorded: a model that didn't answer in time, or a cancellation off another token.
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The client aborted the turn, but its completed calls already cost us.
            var accrued = usage.Accrued;

            // A turn cancelled before any call ran accrued nothing, so there's nothing to write.
            if (accrued != ModelUsage.Zero)
                await WriteCancelledTurnSpendAsync(
                    userId, accrued, (int)stopwatch.ElapsedMilliseconds, countsAgainstCeiling);

            // Re-throw so the endpoint maps the cancellation unchanged.
            throw;
        }
    }

    /// <summary>
    /// Records a <see cref="DefenseSpend"/> for a turn the client cancelled, logging the cost its model calls already
    /// ran up so the day's ledger holds it. Writes on a fresh context with an uncancellable token, since
    /// the request's own context and token are already torn down by the abort.
    /// </summary>
    /// <param name="userId">The user the spend is recorded against.</param>
    /// <param name="accrued">What the turn's completed model calls cost before it was cancelled.</param>
    /// <param name="durationMs">How long the turn ran before it was cancelled, in milliseconds.</param>
    /// <param name="countsAgainstCeiling">
    /// <inheritdoc cref="DefenseSpend.CountsAgainstCeiling" path="/summary"/></param>
    private async Task WriteCancelledTurnSpendAsync(
        Guid userId, ModelUsage accrued, int durationMs, bool countsAgainstCeiling)
    {
        // A fresh context so only the spend row lands, not the cancelled operation's half-built conversation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(CancellationToken.None);

        // The spend fact for the cancelled turn; the examiner's revision count is lost once it threw, so record none.
        DefenseSpendLedger.RecordTurn(
            dbContext, userId, accrued, durationMs, revisions: 0, countsAgainstCeiling, DateTimeOffset.UtcNow);

        // Commit with an uncancellable token, since the request's token is already cancelled on the abort path.
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Appends a turn to a session at the next sequence position.
    /// </summary>
    /// <param name="session">The session to append to.</param>
    /// <param name="role">Who authored the turn.</param>
    /// <param name="content">The turn's text.</param>
    /// <param name="createdAt">When the turn was recorded.</param>
    /// <param name="isHintClick"><inheritdoc cref="DefenseTurn.IsHintClick" path="/summary"/></param>
    /// <returns>The appended turn, whose key is assigned client-side and so is usable before the save.</returns>
    private static DefenseTurn AppendTurn(
        DefenseSession session,
        TranscriptRole role,
        string content,
        DateTimeOffset createdAt,
        bool isHintClick = false)
    {
        // The turn at the next position in the conversation.
        var turn = new DefenseTurn
        {
            SessionId = session.Id,
            Role = role,
            Content = content,
            Sequence = session.Turns.Count,
            CreatedAt = createdAt,
            IsHintClick = isHintClick,
        };

        // Hold it on the session so the caller's save writes it.
        session.Turns.Add(turn);

        // Hand it back for anything that hangs off it.
        return turn;
    }

    /// <summary>
    /// Attaches a student's photos to their message, each at its place in page order.
    /// </summary>
    /// <param name="turn">The student's message.</param>
    /// <param name="photos">The photos the message carries, in page order.</param>
    private static void AttachPhotos(DefenseTurn turn, IReadOnlyList<DefensePhoto> photos)
    {
        // Walk the photos in page order.
        foreach (var (position, photo) in photos.Index())
        {
            // Its place among the message's photos.
            photo.Position = position;

            // Held on the message, so the caller's save links it.
            turn.Photos.Add(photo);
        }
    }

    /// <summary>
    /// Builds the engine's transcript from a session's stored turns, in sequence order, each with the drawings cut out
    /// of the photos it was sent with.
    /// </summary>
    /// <param name="turns">The session's turns, with their photos and the drawings cut out of them.</param>
    /// <param name="cancellationToken">A token to cancel the reads.</param>
    /// <returns>The conversation as the engine reads it.</returns>
    private async Task<Transcript> BuildTranscriptAsync(
        IEnumerable<DefenseTurn> turns, CancellationToken cancellationToken)
    {
        // Each turn with its drawings, read from storage in the order the turn's pages show them.
        var transcriptTurns = await turns
            .OrderBy(turn => turn.Sequence)
            .ToAsyncEnumerable()
            .Select(async (turn, token) => new TranscriptTurn(
                turn.Role, turn.Content, [.. await photoFiles.ReadCropsAsync(turn.Photos, token)]))
            .ToListAsync(cancellationToken);

        // The conversation in order.
        return new Transcript([.. transcriptTurns]);
    }

    /// <summary>
    /// Maps a turn's engine attempts onto rows against the turn they were drafted for. The fallback flag belongs to
    /// the turn rather than to an attempt, so it lands on the last one, which is the attempt it describes.
    /// </summary>
    /// <param name="sessionId">The session the attempts were drafted in.</param>
    /// <param name="turnId">The turn they were drafted for.</param>
    /// <param name="outcome">The turn's outcome, carrying its attempts in order.</param>
    /// <param name="createdAt">When the turn was recorded.</param>
    /// <returns>The attempt rows, in the order they were drafted.</returns>
    private static List<DefenseTurnAttempt> BuildAttempts(
        Guid sessionId, Guid turnId, ExaminerTurnOutcome outcome, DateTimeOffset createdAt) =>
    [
        .. outcome.Attempts.Select((attempt, index) => BuildAttempt(
            sessionId, turnId, index, attempt,
            isSafeFallback: outcome.SafeFallback && index == outcome.Attempts.Count - 1,
            createdAt)),
    ];

    /// <summary>
    /// Maps one engine attempt onto its row and the rows for the calls it made.
    /// </summary>
    /// <param name="sessionId">The session the attempt was drafted in.</param>
    /// <param name="turnId">The turn it was drafted for.</param>
    /// <param name="index">Its place in the turn's run.</param>
    /// <param name="attempt">The attempt itself.</param>
    /// <param name="isSafeFallback">Whether this attempt is the turn's constrained fallback.</param>
    /// <param name="createdAt">When the turn was recorded.</param>
    /// <returns>The attempt row, carrying its calls.</returns>
    private static DefenseTurnAttempt BuildAttempt(
        Guid sessionId, Guid turnId, int index, ExaminerAttempt attempt, bool isSafeFallback,
        DateTimeOffset createdAt)
    {
        // The draft and every verdict passed on it.
        var row = new DefenseTurnAttempt
        {
            SessionId = sessionId,
            TurnId = turnId,
            AttemptIndex = index,
            Reply = attempt.Reply,
            RevisionNote = attempt.RevisionNote,
            MathHolds = attempt.MathCheck.Holds,
            MathCorrection = attempt.MathCheck.Correction,
            MathCloses = attempt.MathCheck.Closes,
            MathComplete = attempt.MathCheck.Complete,
            MathOwed = attempt.MathCheck.Owed,
            Leaks = attempt.LeakCheck.Leaks,
            WhatLeaked = attempt.LeakCheck.WhatLeaked,
            SwitchesLanguage = attempt.LanguageCheck.SwitchesLanguage,
            CandidateLanguage = attempt.LanguageCheck.CandidateLanguage,
            GendersTheReader = attempt.LanguageCheck.GendersTheReader,
            TakesOver = attempt.RouteCheck.TakesOver,
            CandidateWork = attempt.RouteCheck.Work,
            RestatedReferenceStep = attempt.RouteCheck.Restates,
            IsSafeFallback = isSafeFallback,
            CreatedAt = createdAt,
            DurationMs = attempt.DurationMs,
        };

        // The calls it made, keyed off the row's client-side id.
        row.Calls =
        [
            .. attempt.Calls.Select(call => new DefenseAttemptCall
            {
                AttemptId = row.Id,
                Step = call.Step,
                Model = call.Model,
                ReasoningEffort = call.ReasoningEffort,
                Cost = call.Usage.Cost,
                PromptTokens = call.Usage.PromptTokens,
                CompletionTokens = call.Usage.CompletionTokens,
                ReasoningTokens = call.Usage.ReasoningTokens,
                CachedPromptTokens = call.Usage.CachedPromptTokens,
                DurationMs = call.DurationMs,
            }),
        ];

        // Hand back the row with its calls attached.
        return row;
    }

    /// <summary>
    /// Projects a session to its client shape: the statement it is argued against, its turns in order, what the
    /// student said about the conversation, what they hold against its replies, and whether they are graded on it.
    /// </summary>
    /// <param name="session">The session to project.</param>
    /// <param name="target">What the session defends.</param>
    /// <param name="hasOlderStatement">
    /// <inheritdoc cref="DefenseSessionDto" path="/param[@name='HasOlderStatement']"/></param>
    /// <param name="gradedEntry">
    /// The entry the student is graded on for what the session defends, null where nobody grades them on it.
    /// </param>
    /// <param name="endedByExaminer">Whether the examiner's last reply ended the conversation.</param>
    /// <returns>The session's client shape.</returns>
    private DefenseSessionDto ToSessionDto(
        DefenseSession session,
        DefenseTarget target,
        bool hasOlderStatement,
        HostedGrading.GradedEntry? gradedEntry,
        bool endedByExaminer) =>
        // The client shape, graded when the session started while the student's graded entry was counting, and
        // with what a hint does in it now.
        new(session.Id,
            target,
            session.ProblemStatement,
            hasOlderStatement,
            ToTurnDtos(session.Turns),
            ToFeedbackDto(session.Feedback),
            ToReportDtos(session.Reports),
            gradedEntry?.Window.Holds(session.CreatedAt) == true,
            HintFor(endedByExaminer, gradedEntry));

    /// <summary>
    /// Says what asking for a hint does for the student in a conversation now.
    /// </summary>
    /// <param name="endedByExaminer">Whether the examiner's last reply ended the conversation.</param>
    /// <param name="gradedEntry">
    /// The entry the student is graded on for what the conversation defends, null where nobody grades them on it.
    /// </param>
    /// <returns>No hint when the conversation is over, otherwise its cost.</returns>
    private static DefenseHint HintFor(bool endedByExaminer, HostedGrading.GradedEntry? gradedEntry)
    {
        // She has no more questions, so there is no hint to ask.
        if (endedByExaminer)
            return DefenseHint.Unavailable;

        // A hint costs points while the graded entry is counting what the student sends, and nothing otherwise.
        return CostsPointsNow(gradedEntry) ? DefenseHint.CostsPoints : DefenseHint.Free;
    }

    /// <summary>
    /// Says whether what a student sends is graded right now.
    /// </summary>
    /// <param name="gradedEntry">
    /// The entry the student is graded on for what they argue, null where nobody grades them on it.
    /// </param>
    /// <returns>Whether the entry is counting at this instant.</returns>
    private static bool CostsPointsNow(HostedGrading.GradedEntry? gradedEntry) =>
        // The entry counts what the student sends while the present is inside its window
        gradedEntry?.Window.Holds(DateTimeOffset.UtcNow) == true;

    /// <summary>
    /// Projects a session's feedback to its client shape.
    /// </summary>
    /// <param name="feedback">The student's answer, null until they give one.</param>
    /// <returns>The answer's client shape, or null when there is none.</returns>
    private static DefenseFeedbackDto? ToFeedbackDto(DefenseSessionFeedback? feedback) =>
        // Whether the student has answered yet
        feedback is null
            // Nothing to show before they do
            ? null
            // Their outcome and the comment that came with it
            : new DefenseFeedbackDto(feedback.Outcome, feedback.Comment);

    /// <summary>
    /// Projects a session's turns to their client shape, in sequence order, each with the links to its photos and
    /// their drawings.
    /// </summary>
    /// <param name="turns">The turns to project, with their photos and the drawings cut out of them.</param>
    /// <returns>The turns' client shapes.</returns>
    private IReadOnlyList<DefenseTurnDto> ToTurnDtos(IEnumerable<DefenseTurn> turns) =>
        [.. turns
            .OrderBy(turn => turn.Sequence)
            .Select(turn => new DefenseTurnDto(
                turn.Id,
                turn.Role,
                turn.Content,
                turn.CreatedAt,
                photoFiles.LinksFor(turn.Photos),
                turn.IsHintClick))];

    /// <summary>
    /// Projects a session's reports to their client shape.
    /// </summary>
    /// <param name="reports">The reports to project.</param>
    /// <returns>The reports' client shapes.</returns>
    private static IReadOnlyList<DefenseTurnReportDto> ToReportDtos(IEnumerable<DefenseTurnReport> reports) =>
        [.. reports.Select(report => new DefenseTurnReportDto(
            report.TurnId, report.Categories, report.Comment))];

    /// <summary>
    /// One listed conversation as it comes back, its problem still as the columns naming it.
    /// </summary>
    /// <param name="Id"><inheritdoc cref="DefenseSessionListItemDto" path="/param[@name='Id']"/></param>
    /// <param name="Target"><inheritdoc cref="NamedDefenseTargets.Columns" path="/summary"/></param>
    /// <param name="Entry">
    /// The entry the student spent into the round the problem is set in, null for a handout, a round no hosted group
    /// runs, and a round they never entered.
    /// </param>
    /// <param name="StartedAt"><inheritdoc cref="DefenseSession.CreatedAt" path="/summary"/></param>
    /// <param name="Statement"><inheritdoc cref="DefenseSessionListItemDto" path="/param[@name='Statement']"/></param>
    /// <param name="LastActivityAt">
    /// <inheritdoc cref="DefenseSessionListItemDto" path="/param[@name='LastActivityAt']"/></param>
    /// <param name="LastStudentMessage">
    /// <inheritdoc cref="DefenseSessionListItemDto" path="/param[@name='LastStudentMessage']"/></param>
    private sealed record ListRow(
        Guid Id,
        NamedDefenseTargets.Columns Target,
        HostedGrading.SpentEntry? Entry,
        DateTimeOffset StartedAt,
        string Statement,
        DateTimeOffset LastActivityAt,
        string? LastStudentMessage);
}

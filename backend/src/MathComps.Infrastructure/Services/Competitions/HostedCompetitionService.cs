using MathComps.Domain;
using MathComps.Domain.Contracts.Competitions;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Organizations;
using MathComps.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// Implements <see cref="IHostedCompetitionService"/> over the database. A hosted competition is a round of the
/// taxonomy like any other, so everything here is the ordinary archive shape read through the group that says
/// when it runs, the entries students have spent into it, and the grades those entries earn.
/// </summary>
/// <param name="dbContextFactory">The factory minting each operation's database context.</param>
/// <param name="localization">
/// The source of the taxonomy: the localized name and the URL name of the node a competition runs under.
/// </param>
/// <param name="members">Reads whether a student prepares the competitions, and since when.</param>
/// <param name="noteWindow"><inheritdoc cref="IHostedNoteWindow" path="/summary"/></param>
/// <param name="options">The terms a hosted competition runs on.</param>
public sealed class HostedCompetitionService(
    IDbContextFactory<MathCompsDbContext> dbContextFactory,
    IMetadataLocalizationService localization,
    IOrganizationMemberService members,
    IHostedNoteWindow noteWindow,
    IOptions<HostedCompetitionOptions> options)
    : IHostedCompetitionService
{
    /// <inheritdoc cref="HostedCompetitionOptions.MaxNoteChars" path="/summary"/>
    private readonly int _maxNoteChars = options.Value.MaxNoteChars;

    /// <inheritdoc/>
    public async Task<HostedCompetitionsViewDto> GetViewAsync(
        Guid? userId, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Every group with its rounds: the node each round runs under, the season it ran in, when its problems
        // open, and the problems it holds against the number its group announced. Newest first.
        var groups = await dbContext.HostedGroups
            .AsNoTracking()
            .OrderByDescending(group => group.OpensAt)
            .Select(group => new
            {
                group.Id,
                group.Slug,
                group.OpensAt,
                group.ClosesAt,
                group.ClockMinutes,
                group.ProblemCount,
                Rounds = group.Rounds
                    .OrderBy(round => round.Competition.SortPath)
                    .Select(round => new
                    {
                        round.Id,
                        CompetitionPath = round.Competition.Path,
                        SeasonStartYear = round.Season.StartYear,
                        round.VisibleSince,
                        ProblemIds = round.Problems
                            .OrderBy(problem => problem.Number)
                            .Select(problem => problem.Id)
                            .ToList(),
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        // The one entry the reader holds in each competition they have entered. A signed-out visitor holds none,
        // so there is nothing to read.
        var entries = userId is { } reader
            ? await ReadCurrentEntriesAsync(dbContext, reader, cancellationToken)
            : [];

        // When the embargoes are read against.
        var now = DateTimeOffset.UtcNow;

        // Whether the reader prepares competitions, which lifts every embargo and which only an account can do.
        var preparesCompetitions = userId is not null
            && await members.IsMemberAsync(userId.Value, Organization.MathCompsSlug, cancellationToken);

        // The reader's own cells in every competition where their entry has ended, by round.
        var cells = await ReadCellsAsync(
            dbContext,
            [
                .. groups.SelectMany(group => group.Rounds.SelectMany(round =>
                    entries.GetValueOrDefault(round.Id) is { } entry
                        ? new[]
                        {
                            new EntryInRound(
                                entry,
                                new RoundTerms(group.OpensAt, group.ClosesAt, group.ClockMinutes, round.ProblemIds)),
                        }
                        : [])),
            ],
            now,
            cancellationToken);

        // The taxonomy as it stands, which names every node the groups' rounds run under. Read after the groups, so
        // every group listed above already has its names in it.
        var registry = await localization.ReadRegistryAsync(cancellationToken);

        // The view, one group at a time.
        return new HostedCompetitionsViewDto(
            [
            .. groups.Select(group => new HostedGroupDto(
                group.Id,
                group.Slug,
                HostedGroupName.Of(registry, group.Rounds.FirstOrDefault()?.CompetitionPath),
                // What the group is, read off its first round's node like its name
                group.Rounds.FirstOrDefault()?.CompetitionPath is { } firstRoundPath
                    ? registry.GetNodeDescriptions(firstRoundPath)
                    // A group with no rounds yet has no node to read it from
                    : null,
                group.ProblemCount,
                group.ClockMinutes,
                group.OpensAt,
                group.ClosesAt,
                [
                    .. group.Rounds.Select(round => new HostedCompetitionDto(
                        SlugOf(registry, round.CompetitionPath, round.SeasonStartYear),
                        HostedTaxonomy.CategoryOf(round.CompetitionPath),
                        entries.GetValueOrDefault(round.Id) is { } entry
                            ? ToEntryDto(entry, cells.GetValueOrDefault(round.Id))
                            : null,
                        ProblemsPublished: preparesCompetitions
                            || round.VisibleSince is null
                            || round.VisibleSince <= now,
                        ProblemsReady: AreProblemsReady(round.ProblemIds.Count, group.ProblemCount))),
                ])),
            ],
            noteWindow.GraceMinutes,
            preparesCompetitions);
    }

    /// <inheritdoc/>
    public async Task<EntryReadinessDto> GetReadinessAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // What the student's account already holds of what an entry asks for.
        return await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new EntryReadinessDto(
                user.Username != null,
                user.GraduationYear != null || user.HasLeftHighSchool,
                user.Email != null,
                user.RulesAcceptedAt != null,
                user.ProfilePromptDismissedAt != null))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"User {userId} was resolved and then vanished.");
    }

    /// <inheritdoc/>
    public async Task DismissProfilePromptAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Stamp the moment, filtering on it still being unset so hiding it a second time leaves the first one
        // standing rather than rewriting when they asked
        await dbContext.Users
            .Where(user => user.Id == userId && user.ProfilePromptDismissedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(user => user.ProfilePromptDismissedAt, DateTimeOffset.UtcNow),
                cancellationToken);
    }

    /// <inheritdoc/>
    public Task<SpentEntryDto> EnterAsync(
        Guid userId, string competitionSlug, CancellationToken cancellationToken = default)
        // Spent by sitting it, so the clock starts here.
        => SpendEntryAsync(userId, competitionSlug, isForfeit: false, cancellationToken);

    /// <inheritdoc/>
    public Task<SpentEntryDto> ForfeitAsync(
        Guid userId, string competitionSlug, CancellationToken cancellationToken = default)
        // Spent by giving it up, so no clock ever runs.
        => SpendEntryAsync(userId, competitionSlug, isForfeit: true, cancellationToken);

    /// <inheritdoc/>
    public async Task<HostedEntryDto> FinishAsync(
        Guid userId, string competitionSlug, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // The entry the student holds in this competition, tracked so the stamp below saves.
        var entry = await dbContext.HostedEntries.FirstOrDefaultAsync(
            candidate => candidate.UserId == userId && candidate.RoundId == roundId, cancellationToken);

        // Only an entry they are currently sitting can be handed in: one given up was over the moment it was
        // spent, and one already closed cannot close twice.
        if (entry is null || entry.StartedAt is null || entry.FinishedAt is not null)
            throw new HostedEntryNotRunningException();

        // Over where the student said, and the clock they left on it goes with it. Whether that counts as handing
        // in early is arithmetic against the group's clock, which the reader does for itself. Stamped no finer
        // than the row will hold it, so the entry this returns matches the same entry read back.
        entry.FinishedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        // The close itself.
        await dbContext.SaveChangesAsync(cancellationToken);

        // The round the student's own cells are read against. Handing in ended the entry, so they are out.
        var round = await ReadRoundTermsAsync(dbContext, roundId, cancellationToken);

        // Their own cells, where anybody grades them.
        var cells = await ReadCellsAsync(
            dbContext,
            [new EntryInRound(entry, round)],
            DateTimeOffset.UtcNow,
            cancellationToken);

        // The entry as the hand-in left it.
        return ToEntryDto(entry, cells.GetValueOrDefault(roundId));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HostedCompetitionProblemDto>> GetProblemsAsync(
        Guid? userId, string competitionSlug, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // The reader, with whether the embargo below reaches them at all.
        var reader = new HostedReader(
            userId,
            userId is not null
                && await members.IsMemberAsync(userId.Value, Organization.MathCompsSlug, cancellationToken));

        // One instant for everything this read weighs, so the embargo cannot lift between the check that lets
        // the reader in and the one that decides what the set carries.
        var now = DateTimeOffset.UtcNow;

        // The problems are the embargoed thing, so what may be read is settled before anything is read.
        var access = await EnsureEntitledAsync(dbContext, reader, roundId, now, cancellationToken);

        // Their entry with the clock it was given, absent on a set they are reading without one, which is a
        // competition that has closed. A reader with no account holds none, so there is nothing to look for.
        var entry = userId is not null
            ? await dbContext.HostedEntries
                .AsNoTracking()
                .Where(candidate => candidate.UserId == userId && candidate.RoundId == roundId)
                .Select(candidate => new
                {
                    candidate.Id,
                    candidate.UserId,
                    candidate.StartedAt,
                    candidate.FinishedAt,
                    candidate.Round.HostedGroup!.ClockMinutes,
                })
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        // Whether they hold an entry here that has ended, which both the official solution and their own result on
        // each problem wait on. A reader who prepares competitions is held to their clock like everybody else.
        var hasEnded = entry is not null
            && HostedEntryRules.HasEnded(entry.StartedAt, entry.FinishedAt, entry.ClockMinutes, now);

        // The official solution, once their entry has ended. Holding no entry leaves the round's own embargo to say
        // it: a set already public carries its answers to anybody, and one still embargoed is reached only by a
        // reader who prepares competitions, whose run has yet to start.
        var isSolutionOpen = entry is not null
            ? hasEnded
            : access.VisibleSince is null || access.VisibleSince <= now;

        // Their entry once it has ended, for their own result on each problem.
        var resultEntry = entry is not null && hasEnded
            ? new HostedGrading.SpentEntry(
                entry.Id,
                entry.UserId,
                roundId,
                entry.StartedAt,
                entry.FinishedAt,
                access.ClosesAt,
                entry.ClockMinutes)
            : null;

        // The set, in the order the competition sets it.
        return await ReadProblemsAsync(dbContext, userId, roundId, isSolutionOpen, resultEntry, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CompetitionResultsDto> GetResultsAsync(
        Guid? userId, string competitionSlug, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // The round's problems in order, and its group's opening, close and clock.
        var round = await ReadRoundTermsAsync(dbContext, roundId, cancellationToken);

        // Every entry sat into the round, with what the results say about whoever sat it.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => entry.RoundId == roundId && entry.StartedAt != null)
            // A fixed order, so rows the placing leaves level come out the same on every read.
            .OrderBy(entry => entry.Id)
            .Select(entry => new
            {
                entry.Id,
                entry.UserId,
                entry.StartedAt,
                entry.FinishedAt,
                // A deleted account's name and country stay off its row.
                Username = entry.User.IsDeleted ? null : entry.User.Username,
                entry.User.AvatarUrl,
                CountryCode = entry.User.IsDeleted ? null : entry.User.CountryCode,
                entry.User.GraduationYear,
                entry.User.HasLeftHighSchool,
            })
            .ToListAsync(cancellationToken);

        // The reader's own entry among them, absent where they sat none or read with no account.
        var readerEntry = entries.FirstOrDefault(entry => entry.UserId == userId);

        // Nothing is out before the group closes, nor to a reader whose own clock still runs past it.
        if (!HostedEntryRules.AreResultsOut(
                round.ClosesAt,
                readerEntry?.StartedAt,
                readerEntry?.FinishedAt,
                round.ClockMinutes,
                DateTimeOffset.UtcNow))
            throw new HostedResultsNotOutException();

        // Where each entry anybody grades stands on each problem, and how far into its clock its student last wrote
        // about each.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext,
            members,
            [
                .. entries.Select(entry => new HostedGrading.SpentEntry(
                    entry.Id,
                    entry.UserId,
                    roundId,
                    entry.StartedAt,
                    entry.FinishedAt,
                    round.ClosesAt,
                    round.ClockMinutes)),
            ],
            cancellationToken);

        // A row for each graded student who held a conversation about any of the problems inside their entry, with
        // where they were in school read at the group's opening, so the passing of time never moves it.
        var rows = entries
            .Where(entry => gradings.HasSpoken(entry.Id))
            .Select(entry => new HostedResults.UnplacedRow(
                new ResultStudentDto(
                    entry.Username,
                    entry.AvatarUrl,
                    entry.CountryCode,
                    SchoolYear.GradeAt(entry.GraduationYear, entry.HasLeftHighSchool, round.OpensAt)),
                IsReader: entry.UserId == userId,
                [.. round.ProblemIds.Select(problemId => gradings.Of(entry.Id, problemId).Cell)],
                gradings.FinishedAfter(entry.Id)))
            .ToList();

        // The rows in the order they stand.
        return new CompetitionResultsDto(HostedResults.Place(rows));
    }

    /// <inheritdoc/>
    public async Task SetSelfAssessmentAsync(
        Guid userId, string competitionSlug, Guid problemId, string comment,
        CancellationToken cancellationToken = default)
    {
        // What the student wrote, reduced to the text it carries. The words are the whole claim, so a blank
        // one is a bad request rather than a quiet way of dropping what stands.
        var written = comment.TrimToNull() ?? throw new HostedNoteEmptyException();

        // Held to the longest note the competition takes.
        if (written.Length > _maxNoteChars)
            throw new HostedNoteTooLongException();

        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // A note belongs to a run and closes shortly after it.
        await EnsureNotesOpenAsync(dbContext, userId, roundId, cancellationToken);

        // And the problem has to be one of that competition's own, so a claim can't be filed under a set the
        // entry never opened.
        var isOfRound = await dbContext.Problems
            .AsNoTracking()
            .AnyAsync(problem => problem.Id == problemId && problem.RoundId == roundId, cancellationToken);

        // Named one of somebody else's set, which is not this competition's claim to hold.
        if (!isOfRound)
            throw new HostedProblemNotFoundException();

        // One timestamp, so a first claim reads as never revised.
        var claimedAt = DateTimeOffset.UtcNow;

        // Record it as the student's one and only claim about the problem. Keeping the first stamp out of the
        // update leaves a revision the same row, still saying when they first spoke.
        await dbContext.ProblemSelfAssessments
            .Upsert(new ProblemSelfAssessment
            {
                UserId = userId,
                ProblemId = problemId,
                Comment = written,
                CreatedAt = claimedAt,
                UpdatedAt = claimedAt,
            })
            .On(assessment => new { assessment.UserId, assessment.ProblemId })
            .Exclude(assessment => assessment.CreatedAt)
            .RunAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ClearSelfAssessmentAsync(
        Guid userId, string competitionSlug, Guid problemId, CancellationToken cancellationToken = default)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // Taking a note back is open for exactly as long as leaving one is.
        await EnsureNotesOpenAsync(dbContext, userId, roundId, cancellationToken);

        // Drop it, the competition riding in the delete itself. A problem they have claimed nothing about, or
        // one of somebody else's set, leaves them where they asked to be.
        await dbContext.ProblemSelfAssessments
            .Where(assessment => assessment.UserId == userId
                && assessment.ProblemId == problemId
                && assessment.Problem.RoundId == roundId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Spends a student's entry into one competition, whichever way they are spending it, and hands back the
    /// problems it opens.
    /// </summary>
    /// <param name="userId">The student spending it.</param>
    /// <param name="competitionSlug">What addresses the competition the entry is being spent into.</param>
    /// <param name="isForfeit">Whether they are giving the entry up rather than sitting it.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The entry as it now stands, and the set it opens.</returns>
    private async Task<SpentEntryDto> SpendEntryAsync(
        Guid userId, string competitionSlug, bool isForfeit, CancellationToken cancellationToken)
    {
        // A fresh context for this operation.
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The competition the slug addresses.
        var roundId = await ResolveRoundIdAsync(dbContext, competitionSlug, cancellationToken);

        // The group the competition runs in, which is what decides whether it is taking entries at all.
        var group = await dbContext.Rounds
            .AsNoTracking()
            .Where(round => round.Id == roundId && round.HostedGroup != null)
            .Select(round => new
            {
                round.HostedGroup!.OpensAt,
                round.HostedGroup.ClosesAt,
                round.HostedGroup.AllowsReentry,
                round.HostedGroup.ClockMinutes,
                round.HostedGroup.ProblemCount,
                ProblemsHeld = round.Problems.Count,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new HostedCompetitionNotFoundException();

        // One instant for the checks and for whatever they let through, no finer than a stamp written from it
        // will be held, so the entry this returns matches the same entry read back.
        var now = DateTimeOffset.UtcNow.TruncateToMicroseconds();

        // The student, with whether the entry window below reaches them at all.
        var reader = new HostedReader(
            userId,
            await members.IsMemberAsync(userId, Organization.MathCompsSlug, cancellationToken));

        // Announced but not yet open, or past its window: either way there is no entry to take, unless the
        // student is one the window does not hold.
        if (!reader.PreparesCompetitions
            && (group.OpensAt > now || (group.ClosesAt is { } closesAt && closesAt <= now)))
            throw new HostedGroupNotOpenException();

        // Whatever the student already holds here, which is at most one row.
        var entry = await dbContext.HostedEntries.FirstOrDefaultAsync(
            candidate => candidate.UserId == userId && candidate.RoundId == roundId, cancellationToken);

        // An entry is spent once, unless the group it runs in is one students may take again.
        if (entry is not null && !group.AllowsReentry)
            throw new HostedEntryAlreadySpentException();

        // A competition may stand on the site before its problems are picked, so a round short of the number its
        // group announced cannot serve the paper the card promised. Spending an entry into it would cost the
        // student the whole competition for a set nobody finished writing.
        if (!AreProblemsReady(group.ProblemsHeld, group.ProblemCount))
            throw new HostedCompetitionNotReadyException();

        // What an entry asks of the student's account, settled before anything is written. Only a graded run has
        // a result to name the student in, so only a graded one asks anything of the account. Whether the student
        // prepares the competitions is read as the clock starts, so preparing them makes the run a preparer's run.
        if (HostedEntryRules.IsGraded(group.ClosesAt, reader.PreparesCompetitions))
            await EnsureReadyToEnterAsync(dbContext, userId, cancellationToken);

        // The row the student's run is recorded in, which is the one they already hold when they are taking the
        // group again.
        entry ??= Track(dbContext, userId, roundId);

        // Every stamp written afresh, so nothing of a run before it is left standing beside the new one: what
        // they did in that one is their conversations, and those hang off the problem rather than off this.
        entry.StartedAt = isForfeit ? null : now;
        entry.ForfeitedAt = isForfeit ? now : null;
        entry.FinishedAt = null;

        // The set the entry buys, read before the entry is written: a competition the site cannot serve has to
        // refuse the attempt rather than consume what the student spent on it. The timestamps this entry has
        // just been given decide the solution, the row in the database still holding the run this one replaced.
        var problems = await ReadProblemsAsync(
            dbContext,
            userId,
            roundId,
            HostedEntryRules.HasEnded(entry.StartedAt, entry.FinishedAt, group.ClockMinutes, now),
            // No result: a sat entry's clock starts only now, and nobody grades an entry given up.
            resultEntry: null,
            cancellationToken);

        // The write itself. An attempt racing another meets it at the index rather than at the read above, which
        // happened before either of them wrote.
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        // The other attempt got there first, so this one has nothing left to spend.
        catch (DbUpdateException exception) when (IsOneEntryCollision(exception))
        {
            throw new HostedEntryAlreadySpentException();
        }

        // Spending an entry is where the rules are put in front of a student, so the first one they spend is
        // where they accept them. After the entry, so an acceptance is only ever recorded against one taken.
        // Nothing is recorded for a student who was never shown them.
        if (!reader.PreparesCompetitions)
        {
            await dbContext.Users
                .Where(user => user.Id == userId && user.RulesAcceptedAt == null)
                .ExecuteUpdateAsync(
                    update => update.SetProperty(user => user.RulesAcceptedAt, now), cancellationToken);
        }

        // The stamped row paired with the problems read above, with no cells.
        return new SpentEntryDto(ToEntryDto(entry, cells: null), problems);
    }

    /// <summary>
    /// Whether a round holds the paper its group announced.
    /// </summary>
    /// <remarks>
    /// A round short of its group's count is a database nothing here can serve or put right.
    /// </remarks>
    /// <param name="problemsHeld">How many problems the round actually holds.</param>
    /// <param name="problemCount"><inheritdoc cref="HostedGroup.ProblemCount" path="/summary"/></param>
    /// <returns>Whether the problems are there to be handed out.</returns>
    /// <exception cref="InvalidOperationException">The round landed short of the count its group announces.</exception>
    private static bool AreProblemsReady(int problemsHeld, int problemCount)
    {
        // A part-filled round is nobody's legal state, so it is said out loud rather than read as unfinished.
        if (problemsHeld != 0 && problemsHeld != problemCount)
            throw new InvalidOperationException(
                $"A hosted round holds {problemsHeld} problem(s) where its group announces {problemCount}.");

        // Whether the round holds its problems at all.
        return problemsHeld != 0;
    }

    /// <summary>
    /// Throws unless the student's account holds everything an entry asks of them.
    /// </summary>
    /// <remarks>
    /// Checked before the entry goes through, so nothing is ever spent by an account still short of what an
    /// entry asks.
    /// </remarks>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student entering.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    private static async Task EnsureReadyToEnterAsync(
        MathCompsDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        // Whether the account carries what an entry asks for. Having left school answers the graduation question
        // as much as a year does, and leaves no year behind.
        var isReady = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.Id == userId
                    && user.Username != null
                    && (user.GraduationYear != null || user.HasLeftHighSchool)
                    && user.Email != null,
                cancellationToken);

        // Short of what an entry asks for, there is no entry to take.
        if (!isReady)
            throw new HostedEntryProfileIncompleteException();
    }

    /// <summary>
    /// Tracks a student's first entry into one competition.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student entering.</param>
    /// <param name="roundId">The competition entered.</param>
    /// <returns>The tracked entry.</returns>
    private static HostedEntry Track(MathCompsDbContext dbContext, Guid userId, Guid roundId)
    {
        // The row.
        var entry = new HostedEntry { UserId = userId, RoundId = roundId };

        // Tracked for the operation's save.
        dbContext.HostedEntries.Add(entry);

        // Back for the caller to stamp.
        return entry;
    }

    /// <summary>
    /// Says whether a failed save is a second entry into a competition that holds one.
    /// </summary>
    /// <param name="exception">The failure the save reported.</param>
    /// <returns>True when the index over the entries refused the row.</returns>
    private static bool IsOneEntryCollision(DbUpdateException exception) =>
        // Narrow on the index by name: any other violation is a fault rather than a race this understands.
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_hosted_entry_user_id_round_id",
        };

    /// <summary>
    /// Reads one competition's problems with the student's conversations about each, what they claim of their own
    /// solution, and their result on it once their entry has ended.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student reading, null where the reader has no account.</param>
    /// <param name="roundId">The competition whose problems these are.</param>
    /// <param name="isSolutionOpen">
    /// Whether the official solution may be put in front of the reader.
    /// </param>
    /// <param name="resultEntry">
    /// The reader's entry into the competition once it has ended; null where they have no result.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The problems, in the order the competition sets them.</returns>
    private async Task<IReadOnlyList<HostedCompetitionProblemDto>> ReadProblemsAsync(
        MathCompsDbContext dbContext, Guid? userId, Guid roundId, bool isSolutionOpen,
        HostedGrading.SpentEntry? resultEntry, CancellationToken cancellationToken)
    {
        // The set, each problem with its statement in every language, and its solution too where the reader is
        // owed one. Markdown is what the site renders, the raw source standing in on a row that carries none.
        var problems = await dbContext.Problems
            .AsNoTracking()
            .Where(problem => problem.RoundId == roundId)
            .OrderBy(problem => problem.Number)
            .Select(problem => new
            {
                problem.Id,
                problem.Number,
                Statements = problem.Texts
                    .Where(text => text.DocumentType == DocumentType.Statement)
                    .Select(text => new ProblemBody(text.Language, text.MarkdownText ?? text.RawText))
                    .ToList(),

                // Left unread while a clock is running, so nothing withheld ever leaves the database.
                Solutions = isSolutionOpen
                    ? problem.Texts
                        .Where(text => text.DocumentType == DocumentType.Solution)
                        .Select(text => new ProblemBody(text.Language, text.MarkdownText ?? text.RawText))
                        .ToList()
                    : new List<ProblemBody>(),

                // Withheld with the solution, a ladder being the solution told in stages.
                Hints = isSolutionOpen
                    ? problem.Texts
                        .Where(text => text.DocumentType == DocumentType.Hints)
                        .Select(text => new ProblemBody(text.Language, text.MarkdownText ?? text.RawText))
                        .ToList()
                    : new List<ProblemBody>(),
            })
            .ToListAsync(cancellationToken);

        // The ids the conversations are looked up by.
        var problemIds = problems.Select(problem => problem.Id).ToList();

        // The student's conversations about those problems, most recently active first, each cut down to what a
        // row on the problem says. Nothing of what was said comes back: the last line is usually the examiner's
        // challenge, and handing it over would spoil it. A reader with no account has held none.
        var defenses = userId is not null
            ? await dbContext.ProblemDefenses
                .AsNoTracking()
                .Where(defense => problemIds.Contains(defense.ProblemId)
                    && defense.DefenseSession.UserId == userId)
                .OrderByDescending(defense => defense.DefenseSession.Turns.Max(turn => turn.CreatedAt))
                .Select(defense => new
                {
                    defense.ProblemId,
                    Line = new HostedCompetitionDefenseLineDto(
                        SessionId: defense.DefenseSessionId,
                        StartedAt: defense.DefenseSession.CreatedAt),
                })
                .ToListAsync(cancellationToken)
            : [];

        // What the student currently claims about each of those solutions, for the problems they have said
        // anything about. Keyed on them and the problem, so a claim made in an earlier run is still theirs.
        var assessments = userId is not null
            ? await dbContext.ProblemSelfAssessments
                .AsNoTracking()
                .Where(assessment => problemIds.Contains(assessment.ProblemId)
                    && assessment.UserId == userId)
                .ToDictionaryAsync(
                    assessment => assessment.ProblemId,
                    assessment => assessment.Comment,
                    cancellationToken)
            : [];

        // The student's result on each problem, where they have one.
        var results = resultEntry is not null
            ? await ReadProblemResultsAsync(dbContext, resultEntry, problemIds, cancellationToken)
            : null;

        // Each problem with the conversations held about it, what the student makes of their own solution, and their
        // result on it.
        return
        [
            .. problems.Select(problem => new HostedCompetitionProblemDto(
                Id: problem.Id,
                Position: problem.Number,

                // The statement in every language the site is read in.
                Statement: Enum.GetValues<Language>().ToDictionary(
                    language => language,
                    language => BodyIn(problem.Statements, language, DocumentType.Statement)),

                // Withheld while a clock of theirs is running, and read in every language otherwise.
                Solution: isSolutionOpen
                    ? Enum.GetValues<Language>().ToDictionary(
                        language => language,
                        language => BodyIn(problem.Solutions, language, DocumentType.Solution))
                    : null,

                // Withheld with the solution, and read in every language otherwise.
                Hints: isSolutionOpen
                    ? Enum.GetValues<Language>().ToDictionary(
                        language => language,
                        language => HintsIn(problem.Hints, language))
                    : null,

                // The conversations held about this one problem, most recently active first.
                Defenses:
                [
                    .. defenses
                        .Where(defense => defense.ProblemId == problem.Id)
                        .Select(defense => defense.Line),
                ],
                SelfAssessment: assessments.GetValueOrDefault(problem.Id),
                MaxCommentChars: _maxNoteChars,
                Result: results?[problem.Id])),
        ];
    }

    /// <summary>
    /// Reads a student's result on each problem of the round they hold an entry in, where anybody grades it.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="entry">The student's entry, once it has ended.</param>
    /// <param name="problemIds">The round's problems.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The result, keyed by the problem; null where nobody grades the entry.</returns>
    private async Task<Dictionary<Guid, ProblemResultDto>?> ReadProblemResultsAsync(
        MathCompsDbContext dbContext,
        HostedGrading.SpentEntry entry,
        IReadOnlyList<Guid> problemIds,
        CancellationToken cancellationToken)
    {
        // Where the entry stands on each problem.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(dbContext, members, [entry], cancellationToken);

        // Nobody grades it, so there is no result to read.
        if (!gradings.IsGraded(entry.Id))
            return null;

        // How many messages stand in the conversation about each of its grades, where anything was written.
        var messageCounts = await dbContext.HostedGradeComments
            .AsNoTracking()
            .Where(link => link.EntryId == entry.Id && link.Comment.Status == CommentStatus.Active)
            .GroupBy(link => link.ProblemId)
            .Select(thread => new { ProblemId = thread.Key, Count = thread.Count() })
            .ToDictionaryAsync(thread => thread.ProblemId, thread => thread.Count, cancellationToken);

        // Each problem's result.
        return problemIds.ToDictionary(
            problemId => problemId,
            problemId => HostedResults.ResultOf(
                gradings.Of(entry.Id, problemId),
                problemId,
                entry.UserId,
                messageCounts.GetValueOrDefault(problemId)));
    }

    /// <summary>
    /// Reads the entry a student holds in each competition they have entered, which is one per competition:
    /// taking a group again resets the row rather than adding another.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student reading.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The entry, keyed by the round it was taken into.</returns>
    private static async Task<Dictionary<Guid, HostedEntry>> ReadCurrentEntriesAsync(
        MathCompsDbContext dbContext, Guid userId, CancellationToken cancellationToken)
    {
        // Every entry the student holds.
        var entries = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(entry => entry.UserId == userId)
            .ToListAsync(cancellationToken);

        // One per competition, the index over the pair being what makes that so.
        return entries.ToDictionary(entry => entry.RoundId);
    }

    /// <summary>
    /// Throws unless the reader may read a competition's problems, which is
    /// <see cref="HostedEntryRules.EnsureEntitled"/>'s rule asked of a round the site hosts. One it does not
    /// host is no competition, and reads as absent rather than as refused.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="reader">The reader asking.</param>
    /// <param name="roundId">The competition whose problems they are reaching for.</param>
    /// <param name="now">The instant the dates are read against.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The round's embargo, its group's close, and whether the reader holds an entry.</returns>
    private static async Task<RoundAccess> EnsureEntitledAsync(
        MathCompsDbContext dbContext, HostedReader reader, Guid roundId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // The set the projection below reads. Held as its own value so the expression tree captures a set rather
        // than the context around it, which the analyzer reads as disposed by the time the tree runs.
        var allEntries = dbContext.HostedEntries;

        // The student reading.
        var userId = reader.UserId;

        // The round with the window its group runs in and whatever the reader spent into it, absent unless the
        // site hosts it.
        var round = await dbContext.Rounds
            .AsNoTracking()
            .Where(candidate => candidate.Id == roundId && candidate.HostedGroupId != null)
            .Select(candidate => new
            {
                candidate.VisibleSince,
                candidate.HostedGroup!.ClosesAt,
                HoldsEntry = allEntries.Any(entry =>
                    entry.UserId == userId && entry.RoundId == candidate.Id),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new HostedCompetitionNotFoundException();

        // The round's answer in the shape the rule reads.
        var access = new RoundAccess(round.VisibleSince, round.ClosesAt, round.HoldsEntry);

        // And past that it is the same rule a conversation about one of its problems is opened under.
        HostedEntryRules.EnsureEntitled(reader, access, now);

        // The round's window and the reader's entry, as the rule read them.
        return access;
    }

    /// <summary>
    /// Throws unless the student may still say something about a round's solutions: they sat an entry into it
    /// rather than giving it up, the run is no preparer's run, and its grace has not run out, if it has ended at all.
    /// </summary>
    /// <remarks>
    /// Stricter than the read rule above, which lets anybody read a set out of embargo. What a student says
    /// about their own solution is read beside the transcript they argued it in, and that transcript stops
    /// where the entry does, so what is said about it has to stop shortly after.
    /// </remarks>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="userId">The student writing.</param>
    /// <param name="roundId">The competition they are writing under.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    private async Task EnsureNotesOpenAsync(
        MathCompsDbContext dbContext, Guid userId, Guid roundId, CancellationToken cancellationToken)
    {
        // Their entry with the clock it was given, absent unless the site hosts the round and they spent one.
        var entry = await dbContext.HostedEntries
            .AsNoTracking()
            .Where(candidate => candidate.UserId == userId
                && candidate.RoundId == roundId
                && candidate.Round.HostedGroup != null)
            .Select(candidate => new
            {
                candidate.StartedAt,
                candidate.FinishedAt,
                candidate.Round.HostedGroup!.ClockMinutes,
            })
            .FirstOrDefaultAsync(cancellationToken)
            // Nothing spent here, so there is no run of theirs to say anything in.
            ?? throw new HostedEntryRequiredException();

        // An entry given up for the problems was never a run, so nothing was argued in it to speak about.
        if (entry.StartedAt is not { } startedAt)
            throw new HostedEntryNotRunningException();

        // When the student started preparing the competitions, if they still do.
        var preparerSince = await members.GetMemberSinceAsync(userId, Organization.MathCompsSlug, cancellationToken);

        // Nobody grades a preparer's run, so a note under one has no reader.
        if (HostedEntryRules.IsPreparersRun(preparerSince, startedAt))
            throw new HostedEntryNotGradedException();

        // Where the entry stopped counting.
        var endedAt = HostedEntryRules.EndedAt(startedAt, entry.FinishedAt, entry.ClockMinutes);

        // The entry's notes have closed, so the note and the transcript have both settled.
        if (noteWindow.ClosesAt(endedAt) <= DateTimeOffset.UtcNow)
            throw new HostedEntryNotRunningException();
    }

    /// <summary>
    /// One language's text of one kind of one problem: a statement, a solution or a hint document.
    /// </summary>
    /// <param name="Language">The language it is written in.</param>
    /// <param name="Body">The text itself, null on a row that holds none.</param>
    private sealed record ProblemBody(Language Language, string? Body);

    /// <summary>
    /// Picks one language out of one kind of a problem's texts.
    /// </summary>
    /// <remarks>
    /// A hosted problem carries a statement and a solution in every language the site is read in, which the
    /// declaration refuses a group without. A gap throws rather than serving a blank: an empty statement in
    /// front of a student sitting a clock, or a set that says it has been answered and then shows nothing.
    /// </remarks>
    /// <param name="texts">The problem's texts of one kind, one per language it has been written in.</param>
    /// <param name="language">The language wanted.</param>
    /// <param name="documentType"><inheritdoc cref="ProblemText.DocumentType" path="/summary"/></param>
    /// <returns>The text.</returns>
    private static string BodyIn(
        IEnumerable<ProblemBody> texts, Language language, DocumentType documentType) =>
        texts.FirstOrDefault(text => text.Language == language)?.Body
        ?? throw new InvalidOperationException(
            $"A hosted problem carries no {language} {documentType.ToString().ToLowerInvariant()}.");

    /// <summary>
    /// Reads one language's hints out of a problem's hint documents.
    /// </summary>
    /// <remarks>
    /// A language the ladder was never written in reads as no hints, where <see cref="BodyIn"/> refuses the read:
    /// a ladder is optional, and most problems carry none.
    /// </remarks>
    /// <param name="texts">The problem's hint documents, one per language a ladder was written in.</param>
    /// <param name="language">The language wanted.</param>
    /// <returns>The hints, weakest nudge first; empty where none were written.</returns>
    private static IReadOnlyList<string> HintsIn(IEnumerable<ProblemBody> texts, Language language) =>
        HintsDocument.Split(texts.FirstOrDefault(text => text.Language == language)?.Body);

    /// <summary>
    /// Builds what one round is addressed by, in every language the site is read in.
    /// </summary>
    /// <param name="registry">The taxonomy that gives the node its URL names.</param>
    /// <param name="competitionPath">The path of the node the round runs under.</param>
    /// <param name="seasonStartYear">The year the round's season starts in.</param>
    /// <returns>The slug in each language.</returns>
    private static IReadOnlyDictionary<Language, string> SlugOf(
        TaxonomyRegistry registry, string competitionPath, int seasonStartYear) =>
        registry.GetNodeUrlSlugs(competitionPath).ToDictionary(
            urlSlug => urlSlug.Key,
            urlSlug => HostedRoundSlug.Build(urlSlug.Value, seasonStartYear));

    /// <summary>
    /// Reads a slug back into the round it addresses.
    /// </summary>
    /// <remarks>
    /// A slug naming nothing the site hosts is the same answer as one naming nothing at all. Which of the two it
    /// was is no business of the caller's, and saying would tell an unentitled reader that a competition exists.
    /// </remarks>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="competitionSlug">What the caller addressed the competition by.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The round the slug addresses.</returns>
    private async Task<Guid> ResolveRoundIdAsync(
        MathCompsDbContext dbContext, string competitionSlug, CancellationToken cancellationToken)
    {
        // The taxonomy as it stands, which says what each URL name addresses.
        var registry = await localization.ReadRegistryAsync(cancellationToken);

        // A slug not shaped like one this builds, or whose first half names no node in any language, addresses
        // nothing.
        if (!HostedRoundSlug.TryParse(competitionSlug, out var nodeUrlSlug, out var seasonStartYear)
            || registry.FindNodePathByUrlSlug(nodeUrlSlug) is not { } competitionPath)
            throw new HostedCompetitionNotFoundException();

        // The one round that node ran in that season, which is one row: the index over the pair says so.
        var roundId = await dbContext.Rounds
            .AsNoTracking()
            .Where(round => round.Competition.Path == competitionPath
                && round.Season.StartYear == seasonStartYear
                && round.HostedGroupId != null)
            .Select(round => round.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // The round the slug named, absent when the node never ran that season, or ran it somewhere the site
        // does not host.
        return roundId == Guid.Empty ? throw new HostedCompetitionNotFoundException() : roundId;
    }

    /// <summary>
    /// Reads a round's problems in order, with its group's opening, close and clock.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="roundId">The round.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The round, with its group's opening, close and clock.</returns>
    private static Task<RoundTerms> ReadRoundTermsAsync(
        MathCompsDbContext dbContext, Guid roundId, CancellationToken cancellationToken) =>
        // The one round, read through the group it runs in
        dbContext.Rounds
            .AsNoTracking()
            .Where(round => round.Id == roundId)
            .Select(round => new RoundTerms(
                round.HostedGroup!.OpensAt,
                round.HostedGroup.ClosesAt,
                round.HostedGroup.ClockMinutes,
                round.Problems.OrderBy(problem => problem.Number).Select(problem => problem.Id).ToList()))
            .SingleAsync(cancellationToken);

    /// <summary>
    /// Reads the reader's own cells in each competition where their entry has ended, one per problem in the order
    /// the competition sets them. A competition nobody grades them in has none.
    /// </summary>
    /// <param name="dbContext">The operation's database context.</param>
    /// <param name="entries">The reader's entries, each with what reading its cells takes.</param>
    /// <param name="now">The instant the clocks are read against.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The cells, keyed by the round.</returns>
    private async Task<Dictionary<Guid, IReadOnlyList<ResultCellDto>>> ReadCellsAsync(
        MathCompsDbContext dbContext,
        IReadOnlyCollection<EntryInRound> entries,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // The entries that have ended, which is what the reader's own results wait on.
        var entriesWithResults = entries
            .Where(entryInRound => HostedEntryRules.HasEnded(
                entryInRound.Entry.StartedAt,
                entryInRound.Entry.FinishedAt,
                entryInRound.Round.ClockMinutes,
                now))
            .ToList();

        // Where the ones anybody grades stand on each problem of their rounds.
        var gradings = await HostedGrading.ReadProblemGradingsAsync(
            dbContext,
            members,
            [
                .. entriesWithResults.Select(entryInRound => new HostedGrading.SpentEntry(
                    entryInRound.Entry.Id,
                    entryInRound.Entry.UserId,
                    entryInRound.Entry.RoundId,
                    entryInRound.Entry.StartedAt,
                    entryInRound.Entry.FinishedAt,
                    entryInRound.Round.ClosesAt,
                    entryInRound.Round.ClockMinutes)),
            ],
            cancellationToken);

        // Each graded entry's cells, by its round.
        return entriesWithResults
            .Where(entryInRound => gradings.IsGraded(entryInRound.Entry.Id))
            .ToDictionary(
                entryInRound => entryInRound.Entry.RoundId,
                IReadOnlyList<ResultCellDto> (entryInRound) =>
                [
                    .. entryInRound.Round.ProblemIds.Select(problemId =>
                        gradings.Of(entryInRound.Entry.Id, problemId).Cell),
                ]);
    }

    /// <summary>
    /// Picks the <see cref="HostedEntryDto"/> arm an entry's stamps say it is.
    /// </summary>
    /// <param name="entry">The entry to project.</param>
    /// <param name="cells"><inheritdoc cref="SatEntryDto.Cells" path="/summary"/></param>
    /// <returns>The arm matching the way the entry was spent.</returns>
    private static HostedEntryDto ToEntryDto(HostedEntry entry, IReadOnlyList<ResultCellDto>? cells) =>
        // A forfeit stamp is what separates the two, no clock ever having run on one given up.
        entry.ForfeitedAt is { } forfeitedAt
            ? new ForfeitedEntryDto(forfeitedAt)
            : new SatEntryDto(entry.StartedAt!.Value, entry.FinishedAt, cells);

    /// <summary>
    /// One of the reader's entries, with what reading their own cells in it takes.
    /// </summary>
    /// <param name="Entry">The entry.</param>
    /// <param name="Round">The round it was spent into.</param>
    private sealed record EntryInRound(HostedEntry Entry, RoundTerms Round);

    /// <summary>
    /// A round's problems in order, with its group's opening, close and clock.
    /// </summary>
    /// <param name="OpensAt"><inheritdoc cref="HostedGroup.OpensAt" path="/summary"/></param>
    /// <param name="ClosesAt"><inheritdoc cref="HostedGroup.ClosesAt" path="/summary"/></param>
    /// <param name="ClockMinutes"><inheritdoc cref="HostedGroup.ClockMinutes" path="/summary"/></param>
    /// <param name="ProblemIds">The round's problems, in the order the competition sets them.</param>
    private sealed record RoundTerms(
        DateTimeOffset OpensAt, DateTimeOffset? ClosesAt, int ClockMinutes, IReadOnlyList<Guid> ProblemIds);
}

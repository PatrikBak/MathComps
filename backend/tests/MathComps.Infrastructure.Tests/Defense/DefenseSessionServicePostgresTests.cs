using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Ai;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Services.Defense.Content;
using MathComps.Infrastructure.Services.Defense.Dtos;
using MathComps.Infrastructure.Services.Defense.Engine;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Storage;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MathComps.Infrastructure.Tests.Defense;

/// <summary>
/// Integration tests for <see cref="DefenseSessionService"/> against a real PostgreSQL database, with a fake examiner
/// (no live LLM): the conversation flow (start, continue, list, delete), that what the student has said about a
/// conversation comes back with it, that a message carries its photos and every answer links them, that each turn
/// writes an independent spend row that outlives the session, that a turn records every draft it went through and drops
/// them when the turn is rewound past, ownership isolation, the guardrails (message length, the photos a message
/// carries, the student's message cap, per-user spend ceiling), that a turn the client cancels still records the cost
/// its calls billed so aborting can't dodge the ceiling, and that a turn the client aborts once the examiner has
/// answered is saved whole.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class DefenseSessionServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IDefenseSessionService>(fixture), IDisposable
{
    /// <summary>
    /// The user who owns the sessions under test.
    /// </summary>
    private static readonly Guid _ownerId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    /// <summary>
    /// A second user, for the ownership-isolation checks.
    /// </summary>
    private static readonly Guid _otherId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    /// <summary>
    /// The fake examiner's fixed per-turn cost.
    /// </summary>
    private const decimal TurnCost = 0.02m;

    /// <summary>
    /// What each cancelled turn costs before it throws.
    /// </summary>
    private const decimal CancelCost = 0.40m;

    /// <summary>
    /// What one call of a drafted turn bills, small enough that a whole run of drafts stays under the ceiling.
    /// </summary>
    private const decimal DraftCallCost = 0.01m;

    /// <summary>
    /// The note the leak on a drafted turn's first attempt sends back to the generator.
    /// </summary>
    private const string DraftRevisionNote = "REVISION REQUIRED — you gave away the counterexample.";

    /// <summary>
    /// The note a drafted turn's fallback runs under, once the leak has outlasted the revision cap.
    /// </summary>
    private const string DraftHoldNote = "REVISION REQUIRED — write a minimal holding reply instead.";

    /// <summary>
    /// How long the one call of a drafted attempt takes.
    /// </summary>
    private const int DraftCallDurationMs = 1_200;

    /// <summary>
    /// How long each of a drafted turn's three attempts takes, in the order they're made. Distinct per attempt, so a
    /// mapping that wrote one attempt's time onto all of them would show.
    /// </summary>
    private static readonly int[] _draftDurationsMs = [2_100, 1_900, 800];

    /// <summary>
    /// The one call each drafted attempt makes, standing in for a real turn's per-step breakdown.
    /// </summary>
    private static readonly ExaminerStepCall _draftCall = new(
        ExaminerStep.Generate,
        "fake/model",
        ReasoningEffort: null,
        new ModelUsage(DraftCallCost, PromptTokens: 10, CompletionTokens: 2, ReasoningTokens: 0,
            CachedPromptTokens: 0),
        DraftCallDurationMs);

    /// <summary>
    /// The usage — cost and tokens — each cancelled turn runs up before it throws.
    /// </summary>
    private static readonly ModelUsage _cancelUsage = new(
        CancelCost, PromptTokens: 80, CompletionTokens: 10, ReasoningTokens: 0, CachedPromptTokens: 0);

    /// <summary>
    /// The examiner the service runs against: a scripted no-cost fake by default, or one a cancellation test swaps in
    /// to run up cost and then throw mid-turn. Read by <see cref="ConfigureServices"/>, so a test sets it before the
    /// run.
    /// </summary>
    private IExaminer _examiner = new FakeExaminer(
        new ModelUsage(TurnCost, PromptTokens: 150, CompletionTokens: 25, ReasoningTokens: 0, CachedPromptTokens: 0));

    /// <summary>
    /// The source a cancellation test cancels mid-turn (through the examiner) to stand in for the client aborting; its
    /// token is the one passed to the call, so the service sees a genuine cancellation of its own token.
    /// </summary>
    private CancellationTokenSource? _abort;

    /// <summary>
    /// The content every start resolves against, whatever kind of target it names.
    /// </summary>
    private readonly FakeDefenseContentResolver _content = new();

    /// <summary>
    /// The gate serializing a user's turns, which a test can hold to stand in for another of the user's turns
    /// under way.
    /// </summary>
    private readonly DefenseUserTurnGate _gate = new();

    /// <summary>
    /// The problem of a hosted competition, which is what a session defending something other than a handout
    /// environment is pointed at.
    /// </summary>
    private readonly Guid _problemId = Guid.CreateVersion7();

    /// <summary>
    /// The round that problem sits in, which is the competition it was set in.
    /// </summary>
    private readonly Guid _roundId = Guid.CreateVersion7();

    /// <summary>
    /// The problem set in the practice round, which nobody is graded on.
    /// </summary>
    private readonly Guid _practiceProblemId = Guid.CreateVersion7();

    /// <summary>
    /// The round the practice problem was set in.
    /// </summary>
    private readonly Guid _practiceRoundId = Guid.CreateVersion7();

    /// <summary>
    /// The problem parked among the proposals, which no competition sets.
    /// </summary>
    private readonly Guid _proposedProblemId = Guid.CreateVersion7();

    /// <summary>
    /// A problem of the archive with hints and a solution, in a round no group runs.
    /// </summary>
    private readonly Guid _archiveProblemId = Guid.CreateVersion7();

    /// <summary>
    /// The private store the photos' files are kept in, holding a file for every drawing a test keeps.
    /// </summary>
    private readonly FakePrivateObjectStore _store = new();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The examiner the service runs against — a fake, so no LLM is called and the turn's spend is deterministic.
        services.AddScoped(_ => _examiner);

        // Tight caps so the guardrails are cheap to trip.
        services.Configure<DefenseLimits>(limits =>
        {
            limits.MaxCandidateChars = 100;
            limits.MaxMessagesPerDefense = 2;
            limits.MaxPhotosPerMessage = 3;
            limits.DailySpendCeilingPerUser = 1.00m;
        });

        // A minimal examiner config so the session's snapshot is a real settings object, not null members. The
        // paths point at the real templates and notes, since the snapshot provider below actually reads them.
        services.Configure<ExaminerSettings>(examiner =>
        {
            examiner.Generate = new ChatStepSettings { Prompt = "Prompts/generate.txt", Model = "fake/model" };
            examiner.MathCheck = new ChatStepSettings { Prompt = "Prompts/math-check.txt", Model = "fake/model" };
            examiner.LeakCheck = new ChatStepSettings { Prompt = "Prompts/leak-check.txt", Model = "fake/model" };
            examiner.LanguageCheck =
                new ChatStepSettings { Prompt = "Prompts/language-check.txt", Model = "fake/model" };
            examiner.RouteCheck = new ChatStepSettings { Prompt = "Prompts/route-check.txt", Model = "fake/model" };
            examiner.Notes = ExaminerNotesFixture.Shipped();
            examiner.MaxRevisions = 3;
        });

        // Builds the session snapshot from the config above; this test bypasses AddExaminer, so it's registered
        // directly.
        services.AddSingleton<IExaminerConfigSnapshotProvider, ExaminerConfigSnapshotProvider>();

        // Stands in for the site's own content the examiner is served from.
        services.AddSingleton<IDefenseContentResolver<DefenseTarget>>(_ => _content);

        // Serializes a user's concurrent turns.
        services.AddSingleton<IDefenseUserTurnGate>(_gate);

        // What the guard asks about the student arguing.
        services.AddOrganizationMembers();

        // Says whether the target being argued may be argued at all.
        services.AddScoped<IDefenseTargetGuard, DefenseTargetGuard>();

        // The display names a competition problem is listed under.
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();

        // Links to the private store's files, each naming the file it reaches.
        services.AddSingleton<IPrivateFileLinks, StandInFileLinks>();

        // The store the drawings are read back from.
        services.AddSingleton<IObjectReader>(_store);

        // The photos' files: the links to them and the drawings read back.
        services.AddSingleton<IDefensePhotoFiles, DefensePhotoFiles>();

        // The service under test.
        services.AddScoped<IDefenseSessionService, DefenseSessionService>();
    }

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // Two users, so ownership isolation can be checked.
        context.Users.AddRange(
            new User { Id = _ownerId, ExternalId = "ext-owner", Username = "Owner" },
            new User { Id = _otherId, ExternalId = "ext-other", Username = "Other" });

        // Everything below exists to make one hosted problem, which a session can defend as well as a handout
        // environment.

        // The season the round sits in.
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the competition node hangs off.
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // The graded group running it, open and not yet closed, so nothing but the entry decides who may argue.
        var group = new HostedGroup
        {
            Id = Guid.CreateVersion7(),
            Slug = "mc-open",
            OpensAt = DateTimeOffset.UtcNow.AddDays(-1),
            ClosesAt = DateTimeOffset.UtcNow.AddYears(1),
            ClockMinutes = 180,
            AllowsReentry = false,
            ProblemCount = 1,
        };
        context.HostedGroups.Add(group);

        // Its one round, embargoed until the group closes, which is what an entry buys past.
        context.Rounds.Add(new Round
        {
            Id = _roundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-advanced-september").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = group.ClosesAt,
            HostedGroupId = group.Id,
        });

        // And the problem itself, which the problem-target tests argue.
        context.Problems.Add(new Problem
        {
            Id = _problemId,
            RoundId = _roundId,
            Number = 1,
            Slug = "mathcomps-advanced-september",
        });

        // The entry that lets the owner argue the problem, and which the other user has not taken.
        context.HostedEntries.Add(new HostedEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = _ownerId,
            RoundId = _roundId,
            StartedAt = DateTimeOffset.UtcNow,
        });

        // The practice group beside it, which never closes and so grades nobody.
        var practiceGroup = new HostedGroup
        {
            Id = Guid.CreateVersion7(),
            Slug = "mc-practice",
            OpensAt = DateTimeOffset.UtcNow.AddDays(-1),
            ClosesAt = null,
            ClockMinutes = 30,
            AllowsReentry = true,
            ProblemCount = 1,
        };
        context.HostedGroups.Add(practiceGroup);

        // Its round, embargoed with no date to lift at, which a group that never closes is free to carry: the
        // entry is the only way through to its problems.
        context.Rounds.Add(new Round
        {
            Id = _practiceRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-practice").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = DateTimeOffset.MaxValue,
            HostedGroupId = practiceGroup.Id,
        });

        // And the problem the practice conversations argue.
        context.Problems.Add(new Problem
        {
            Id = _practiceProblemId,
            RoundId = _practiceRoundId,
            Number = 1,
            Slug = "mathcomps-practice-september",
        });

        // The entry that buys the owner past the practice round's embargo, which the practice group hands out
        // again and again.
        context.HostedEntries.Add(new HostedEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = _ownerId,
            RoundId = _practiceRoundId,
            StartedAt = DateTimeOffset.UtcNow,
        });

        // A round of the proposals node, which no group runs.
        var proposalsRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = proposalsRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-proposals").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = DateTimeOffset.MaxValue,
        });

        // And the problem the proposals conversations argue.
        context.Problems.Add(new Problem
        {
            Id = _proposedProblemId,
            RoundId = proposalsRoundId,
            Number = 1,
            Slug = "mathcomps-proposals-1",
        });

        // The proposal filing it in the pool, quoted by a number the problem's own row doesn't share.
        context.Proposals.Add(new Proposal
        {
            ProblemId = _proposedProblemId,
            OrganizationId = SelectionSeed.MathCompsId(context),
            Number = 21,
            Title = "Proposal 21",
            Area = ProposalArea.Algebra,
        });

        // The root an archive competition hangs off.
        CompetitionTreeSeed.Root(context, "imo", 1);

        // An archive round, open and run by no group.
        var archiveRoundId = Guid.CreateVersion7();
        context.Rounds.Add(new Round
        {
            Id = archiveRoundId,
            CompetitionId = CompetitionTreeSeed.Chain(context, "imo").Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 7, 1),
        });

        // Its problem, the one the archive conversations argue, with the solution and hints that open it to anybody.
        context.Problems.Add(new Problem
        {
            Id = _archiveProblemId,
            RoundId = archiveRoundId,
            Number = 3,
            Slug = "imo-2026-3",
        });

        // Its solution and hints.
        context.ProblemTexts.AddRange(
            SelectionSeed.NewText(_archiveProblemId, DocumentType.Solution, Language.EN, 1),
            SelectionSeed.NewText(_archiveProblemId, DocumentType.Hints, Language.EN, 1));

        // Commit the seed.
        await context.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // Drop the last cancellation source a cancel test left behind.
        _abort?.Dispose();

        // No finalizer to run.
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Starting a session seeds the opener and the student turn, appends the examiner's reply, and writes one spend
    /// row for the turn.
    /// </summary>
    [Fact]
    public Task Start_creates_the_three_turns_and_a_spend_row() => RunTestAsync(async service =>
    {
        // Open a session with the student's first message
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The conversation is opener, student, examiner — in that order
        Assert.Equal(
            [TranscriptRole.Examiner, TranscriptRole.Candidate, TranscriptRole.Examiner],
            session.Turns.Select(turn => turn.Role));

        // The opener is the examiner's own line rather than anything the caller sent, the student turn is what
        // they wrote, and the examiner had something to say
        Assert.StartsWith("Hi, I'm Mathilda", session.Turns[0].Content, StringComparison.Ordinal);
        Assert.Equal("my defense", session.Turns[1].Content);
        Assert.NotEmpty(session.Turns[2].Content);

        // The turn wrote exactly one spend row carrying the fake examiner's cost and tokens
        await QueryAsync(async context =>
        {
            // The user's spend rows
            var spends = await context.DefenseSpends.Where(spend => spend.UserId == _ownerId).ToListAsync();

            // One row, carrying the turn's cost and tokens
            var spend = Assert.Single(spends);
            Assert.Equal(TurnCost, spend.Cost);
            Assert.Equal(150, spend.PromptTokens);
            Assert.Equal(25, spend.CompletionTokens);
        });
    });

    /// <summary>
    /// Continuing a session appends the student turn and the examiner's reply, and writes a second spend row.
    /// </summary>
    [Fact]
    public Task Continue_appends_two_turns_and_a_second_spend_row() => RunTestAsync(async service =>
    {
        // Open a session
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Continue it with a second student message
        var continued = await service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN);

        // A message typed by the student is no hint click
        Assert.All(continued.Turns, turn => Assert.False(turn.IsHintClick));

        // The two new turns are appended after the opening three
        Assert.Equal(
            [
                TranscriptRole.Examiner, TranscriptRole.Candidate, TranscriptRole.Examiner,
                TranscriptRole.Candidate, TranscriptRole.Examiner,
            ],
            continued.Turns.Select(turn => turn.Role));

        // The new student turn holds what was sent
        Assert.Equal("my next point", continued.Turns[3].Content);

        // Continue rebuilds the target from the stored rows rather than echoing a caller's copy, and its two
        // halves are same-typed strings, so nothing but this pins them the right way round
        Assert.Equal(new HandoutEnvironmentTarget("handout-1", "prob-1"), continued.Target);

        // Count the user's spend rows
        var spendCount = await QueryValueAsync(context =>
            context.DefenseSpends.CountAsync(spend => spend.UserId == _ownerId));

        // One row per turn — two in all
        Assert.Equal(2, spendCount);
    });

    /// <summary>
    /// A continued conversation still carries what the student has already said about it. Both the answer and the
    /// reports are absent-by-default on the entity, so a load that skips either hands back a conversation claiming
    /// nothing was ever said about it, with nothing thrown to give it away.
    /// </summary>
    [Fact]
    public Task Continue_carries_what_was_already_said_about_the_conversation() => RunTestAsync(async service =>
    {
        // Open a session
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The examiner's reply
        var replyId = started.Turns[^1].Id;

        // Everything the student has already said about the conversation
        await QueryAsync(async context =>
        {
            // What they hold against that reply
            context.DefenseTurnReports.Add(
                NewReport(started.Id, replyId, DefenseReportCategory.SaidSomethingWrong, "which case?"));

            // And their answer for the conversation as a whole
            context.DefenseSessionFeedbacks.Add(NewFeedback(started.Id, DefenseOutcome.NotEnoughHelp));

            // Commit the seed
            await context.SaveChangesAsync();
        });

        // Take the conversation one turn further
        var continued = await service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN);

        // The answer for the conversation comes back with it
        Assert.Equal(DefenseOutcome.NotEnoughHelp, continued.Feedback?.Outcome);

        // And so does what is held against the earlier reply
        var report = Assert.Single(continued.Reports);
        Assert.Equal(replyId, report.TurnId);
    });

    /// <summary>
    /// A problem's sessions come back ordered by when they were last spoken in and not by when they were started,
    /// so the leading one is the conversation the student was last in.
    /// </summary>
    [Fact]
    public Task List_puts_the_session_spoken_in_most_recently_first() => RunTestAsync(async service =>
    {
        // Two sessions against the same problem
        var older = await service.StartAsync(_ownerId, Request("prob-1", "older"));
        var newer = await service.StartAsync(_ownerId, Request("prob-1", "newer"));

        // Take the one started first further
        await service.ContinueAsync(_ownerId, older.Id, new ContinueDefenseRequest("back to this one"), Language.EN);

        // List the problem's sessions
        var sessions = await service.ListAsync(
            _ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1"));

        // The continued one leads, ahead of the one started after it
        Assert.Equal([older.Id, newer.Id], sessions.Select(session => session.Id));
    });

    /// <summary>
    /// Listing returns only the user's sessions for the given problem.
    /// </summary>
    [Fact]
    public Task List_filters_by_user_and_problem() => RunTestAsync(async service =>
    {
        // Two problems for the owner, and one for the other user
        var first = await service.StartAsync(_ownerId, Request("prob-1", "first"));
        await service.StartAsync(_ownerId, Request("prob-2", "other problem"));
        await service.StartAsync(_otherId, Request("prob-1", "someone else"));

        // List the owner's sessions for problem 1
        var sessions = await service.ListAsync(
            _ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1"));

        // Only the owner's single prob-1 session comes back
        var listed = Assert.Single(sessions);
        Assert.Equal(first.Id, listed.Id);
    });

    /// <summary>
    /// A listed session carries the whole conversation as the client reads it: every turn in order under its own
    /// id, the answer for the conversation, and what the student holds against a reply, every enum among them
    /// round-tripping through its own database type. This read builds its own projection rather than sharing
    /// the mapper the start and continue paths use, so nothing but this pins what it assembles.
    /// </summary>
    [Fact]
    public Task List_returns_the_conversation_in_the_shape_the_client_reads() => RunTestAsync(async service =>
    {
        // A conversation: the opener, the student, and the reply
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The examiner's reply
        var replyId = started.Turns[^1].Id;

        // Every way a reply can go wrong, the categories a report can name together
        List<DefenseReportCategory> faults = [.. DefenseReportCategory.Failures];

        // Everything the student has said about the conversation
        await QueryAsync(async context =>
        {
            // One report naming every fault there is, so every one of them is read back
            context.DefenseTurnReports.Add(new DefenseTurnReport
            {
                SessionId = started.Id,
                TurnId = replyId,
                Categories = faults,
                Comment = "she just told me",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });

            // And their answer for the conversation as a whole
            context.DefenseSessionFeedbacks.Add(NewFeedback(started.Id, DefenseOutcome.FoundTheMistake));

            // Commit the seed
            await context.SaveChangesAsync();
        });

        // Re-read the conversation
        var listed = Assert.Single(
            await service.ListAsync(_ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1")));

        // Its turns come back in order, each under its author
        Assert.Equal(
            [TranscriptRole.Examiner, TranscriptRole.Candidate, TranscriptRole.Examiner],
            listed.Turns.Select(turn => turn.Role));

        // Each turn carries its own words
        Assert.Equal("my defense", listed.Turns[1].Content);

        // And its own identity, which is what a report is held against
        Assert.Equal(replyId, listed.Turns[^1].Id);

        // What the student made of the conversation as a whole
        Assert.Equal(DefenseOutcome.FoundTheMistake, listed.Feedback?.Outcome);

        // And every way the reply went wrong, in the order the report holds them
        var report = Assert.Single(listed.Reports);
        Assert.Equal(faults, report.Categories);

        // Along with what the student said in their own words
        Assert.Equal("she just told me", report.Comment);
    });

    /// <summary>
    /// A conversation comes back under the statement it was started on, and is flagged once what it defends no
    /// longer has that statement in any language. Listing and continuing each weigh that on their own, so both are
    /// read.
    /// </summary>
    [Fact]
    public Task A_conversation_carries_its_statement_and_says_when_no_language_still_has_it() =>
        RunTestAsync(async service =>
    {
        // The environment every conversation here defends
        var target = new HandoutEnvironmentTarget("handout-1", "prob-1");

        // A conversation, started on the statement the problem has
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The problem written in another language besides
        _content.CurrentStatements = new Dictionary<Language, string>
        {
            [Language.EN] = "the statement in another language",
            [Language.SK] = FakeDefenseContentResolver.Statement,
        };

        // The conversation, read back
        var current = Assert.Single(await service.ListAsync(_ownerId, target));

        // Under the statement it was started on
        Assert.Equal(FakeDefenseContentResolver.Statement, current.Statement);

        // Which a language still has
        Assert.False(current.HasOlderStatement);

        // The problem revised since, so no language has it any more
        _content.CurrentStatements = new Dictionary<Language, string>
        {
            [Language.EN] = "the statement in another language",
            [Language.SK] = "the revised statement",
        };

        // The conversation, read back again
        var listed = Assert.Single(await service.ListAsync(_ownerId, target));

        // Still under the statement it was started on
        Assert.Equal(FakeDefenseContentResolver.Statement, listed.Statement);

        // Now said to be argued against an older one
        Assert.True(listed.HasOlderStatement);

        // The conversation, taken one turn further
        var continued = await service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN);

        // Said to be argued against an older one there too
        Assert.True(continued.HasOlderStatement);
    });

    /// <summary>
    /// A turn whose problem's statements cannot be read is refused before anything is written, so the message the
    /// student sends again after the error lands once.
    /// </summary>
    [Fact]
    public Task Continue_saves_nothing_when_the_statements_cannot_be_read() => RunTestAsync(async service =>
    {
        // A conversation, its first exchange in
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The source of the problem's statements, unreadable from here on
        _content.StatementsFail = true;

        // The next turn, refused
        await Assert.ThrowsAsync<HttpRequestException>(
            () => service.ContinueAsync(
                _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN));

        // The conversation's turns, as stored
        var turnCount = await QueryValueAsync(context =>
            context.DefenseTurns.CountAsync(turn => turn.SessionId == started.Id));

        // Still the opener, the first message and the reply to it
        Assert.Equal(3, turnCount);

        // The user's spend rows
        var spendCount = await QueryValueAsync(context =>
            context.DefenseSpends.CountAsync(spend => spend.UserId == _ownerId));

        // The start's alone, the refused turn having cost nothing
        Assert.Equal(1, spendCount);
    });

    /// <summary>
    /// An environment id is unique only within its handout, not site-wide, so listing must scope by both: the same
    /// id string in a different handout is a different environment entirely.
    /// </summary>
    [Fact]
    public Task List_scopes_by_handout_not_just_environment_id() => RunTestAsync(async service =>
    {
        // The same environment id, "prob-1", in two different handouts
        var inFirstHandout = await service.StartAsync(_ownerId, Request("prob-1", "first handout"));
        await service.StartAsync(_ownerId, Request("prob-1", "second handout", handoutContentId: "handout-2"));

        // List against handout-1's prob-1
        var sessions = await service.ListAsync(
            _ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1"));

        // Only that handout's session comes back
        var listed = Assert.Single(sessions);
        Assert.Equal(inFirstHandout.Id, listed.Id);

        // And it names the environment the right way round. The two halves are same-typed strings, so a swapped
        // projection would otherwise sail past every filter assertion above.
        Assert.Equal(new HandoutEnvironmentTarget("handout-1", "prob-1"), listed.Target);
    });

    /// <summary>
    /// Listing all of a user's sessions returns every problem's sessions ordered by when they were last spoken in
    /// rather than when they were started, each carrying its statement and the student's most recent message, and
    /// excludes other users' sessions.
    /// </summary>
    [Fact]
    public Task ListAll_returns_every_problem_last_spoken_in_first_with_statement_and_preview() =>
        RunTestAsync(async service =>
    {
        // Three sessions for the owner across two problems, and one for another user
        var first = await service.StartAsync(_ownerId, Request("prob-1", "first"));
        var second = await service.StartAsync(_ownerId, Request("prob-2", "second"));
        var third = await service.StartAsync(_ownerId, Request("prob-1", "third"));
        await service.StartAsync(_otherId, Request("prob-1", "someone else"));

        // Take the oldest one further, so activity order and creation order disagree
        await service.ContinueAsync(_ownerId, first.Id, new ContinueDefenseRequest("one more thing"), Language.EN);

        // List every session the owner holds
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Only the owner's three come back, across both problems, most recently active first
        Assert.Equal([first.Id, third.Id, second.Id], sessions.Select(session => session.Id));

        // The one that was just continued
        var continued = sessions[0];

        // It carries its target, snapshotted statement, and the student's most recent message
        Assert.Equal(new NamedHandoutTarget("handout-1", "prob-1"), continued.Target);
        Assert.Equal(FakeDefenseContentResolver.Statement, continued.Statement);
        Assert.Equal("one more thing", continued.LastStudentMessage);

        // And its stamp came from that appended turn, later than every other session's
        Assert.True(continued.LastActivityAt > sessions[1].LastActivityAt);
    });

    /// <summary>
    /// A conversation about a competition problem is listed alongside the handout ones, named by the competition
    /// it was set in, since the student's own side has nothing to resolve a problem's identity against. An
    /// embargoed round is no reason to hold it back: the student holds the entry that bought them past it.
    /// </summary>
    [Fact]
    public Task ListAll_names_a_competition_conversation_by_where_its_problem_comes_from() =>
        RunTestAsync(async service =>
    {
        // The owner's conversation about a handout environment
        var handout = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The owner's second conversation, about a hosted problem whose round is still under embargo
        var competition = await service.StartAsync(
            _ownerId,
            ProblemRequest(_problemId, "my defense"));

        // Listing the owner's conversations
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Which comes back with both, the competition one first
        Assert.Equal([competition.Id, handout.Id], sessions.Select(session => session.Id));

        // The competition one names a problem rather than a handout environment
        var target = Assert.IsType<NamedCompetitionTarget>(sessions[0].Target);

        // Carrying what addresses the problem
        Assert.Equal(_problemId, target.ProblemId);

        // What addresses the competition it was set in
        Assert.Equal("advanced-september-2026", target.CompetitionSlug);

        // And the slug the archive knows the problem by
        Assert.Equal("mathcomps-advanced-september", target.Slug);

        // Named as every competition down to the one that set it, in the language asked for
        Assert.Equal(
            ["Mathilding", "Advanced", "September"],
            target.Source.Competition.Select(node => node.DisplayName));

        // Along with the season's own year and the problem's place in the competition
        Assert.Equal(2026, target.Source.StartYear);
        Assert.Equal(1, target.Source.Number);

        // And it carries the statement its competition is still holding back from everybody else
        Assert.Equal(FakeDefenseContentResolver.Statement, sessions[0].Statement);

        // It started inside the owner's graded run, which is what keeps it from being taken back; the handout one
        // was argued under no round at all
        Assert.True(sessions[0].IsGraded);
        Assert.False(sessions[1].IsGraded);
    });

    /// <summary>
    /// A conversation about an archive problem is listed beside a competition one and named apart from it: by the
    /// problem's archive slug and where it comes from, with no competition of the site's to address.
    /// </summary>
    [Fact]
    public Task ListAll_names_an_archive_conversation_apart_from_a_competition_one() => RunTestAsync(async service =>
    {
        // The owner's conversation about an archive problem with hints
        var archive = await service.StartAsync(_ownerId, ProblemRequest(_archiveProblemId, "my defense"));

        // And one about the hosted problem the seeded entry lets them argue
        var competition = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // Listing the owner's conversations
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Which holds both, the later one first
        Assert.Equal([competition.Id, archive.Id], sessions.Select(session => session.Id));

        // The competition one is still named by its competition
        Assert.IsType<NamedCompetitionTarget>(sessions[0].Target);

        // The archive one is named as the archive's
        var target = Assert.IsType<NamedArchiveTarget>(sessions[1].Target);

        // Carrying what addresses the problem
        Assert.Equal(_archiveProblemId, target.ProblemId);
        Assert.Equal("imo-2026-3", target.Slug);

        // Named as the competition that set it, in the language asked for
        Assert.Equal(["IMO"], target.Source.Competition.Select(node => node.DisplayName));

        // Along with the season's own year and the problem's place in the competition
        Assert.Equal(2026, target.Source.StartYear);
        Assert.Equal(3, target.Source.Number);

        // And nobody grades it, there being no round anybody entered
        Assert.False(sessions[1].IsGraded);
    });

    /// <summary>
    /// A conversation about a proposal is listed beside the competition ones, named by the number and the working
    /// name the reviewers quote it by, since no competition has set it.
    /// </summary>
    [Fact]
    public Task ListAll_names_a_proposals_conversation_by_its_number_and_title() => RunTestAsync(async service =>
    {
        // The owner reviews the proposals, which takes their address on the MathComps organization's list
        await MakeOwnerReviewerAsync();

        // The owner's conversation about a problem parked among the proposals
        var proposal = await service.StartAsync(_ownerId, ProblemRequest(_proposedProblemId, "my defense"));

        // And one about the hosted problem the seeded entry lets them argue
        var competition = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // Listing the owner's conversations
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Which holds both, the later one first
        Assert.Equal([competition.Id, proposal.Id], sessions.Select(session => session.Id));

        // The competition one is still named by its competition
        Assert.IsType<NamedCompetitionTarget>(sessions[0].Target);

        // And the proposal one by the proposal filing its problem
        Assert.Equal(
            new NamedProposalTarget(
                _proposedProblemId, Organization.MathCompsSlug, "mathcomps-proposals-1", 21, "Proposal 21"),
            sessions[1].Target);
    });

    /// <summary>
    /// A problem a paper took keeps the proposal that filed it, yet in a competition's round it goes by that
    /// competition. The working name is the reviewers' own, so a student arguing the problem under an entry sees it
    /// named like any competition problem.
    /// </summary>
    [Fact]
    public Task ListAll_names_a_problem_a_paper_took_by_its_competition() => RunTestAsync(async service =>
    {
        // The hosted problem came from the proposals, whose row stays once a paper takes the problem
        await QueryAsync(async context =>
        {
            // The proposal filing the hosted problem
            context.Proposals.Add(new Proposal
            {
                ProblemId = _problemId,
                OrganizationId = SelectionSeed.MathCompsId(context),
                Number = 22,
                Title = "Proposal 22",
                Area = ProposalArea.Algebra,
            });

            // Commit the proposal
            await context.SaveChangesAsync();
        });

        // The student's conversation about the hosted problem, under the seeded entry
        await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // Listing the student's conversations
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Which names the problem by its competition rather than by the proposal
        Assert.IsType<NamedCompetitionTarget>(Assert.Single(sessions).Target);
    });

    /// <summary>
    /// A conversation about a proposal leaves the list once the proposal is deleted, while the owner's other
    /// conversations stay.
    /// </summary>
    [Fact]
    public Task ListAll_leaves_out_a_conversation_about_a_deleted_proposal() => RunTestAsync(async service =>
    {
        // The owner reviews the proposals, which takes their address on the MathComps organization's list
        await MakeOwnerReviewerAsync();

        // The owner's conversation about a problem parked among the proposals
        await service.StartAsync(_ownerId, ProblemRequest(_proposedProblemId, "my defense"));

        // And one about the hosted problem the seeded entry lets them argue
        var competition = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // The proposal deleted afterwards
        await DeleteTheProposalAsync();

        // Listing the owner's conversations
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // Which holds the competition one alone
        Assert.Equal([competition.Id], sessions.Select(session => session.Id));
    });

    /// <summary>
    /// Every message asks again whether the student may argue what the conversation defends, so one who lost the
    /// right since it started is refused the next message, and the examiner never sees it.
    /// </summary>
    [Fact]
    public Task A_conversation_about_a_deleted_proposal_takes_no_further_message() => RunTestAsync(async service =>
    {
        // The owner reviews the proposals, which takes their address on the MathComps organization's list
        await MakeOwnerReviewerAsync();

        // The owner's conversation about a problem parked among the proposals
        var session = await service.StartAsync(_ownerId, ProblemRequest(_proposedProblemId, "my defense"));

        // The proposal deleted afterwards
        await DeleteTheProposalAsync();

        // The next message is refused, like a problem that is not there
        await Assert.ThrowsAsync<HostedProblemNotFoundException>(
            () => service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second"), Language.EN));

        // And nothing was appended to the conversation
        Assert.Equal(3, await QueryValueAsync(context => context.DefenseTurns
            .CountAsync(turn => turn.SessionId == session.Id)));
    });

    /// <summary>
    /// A session rewound to the examiner's opener has no student message left, which the listing reports as none.
    /// </summary>
    [Fact]
    public Task ListAll_reports_no_student_message_when_the_student_has_none() =>
        RunTestAsync(async service =>
    {
        // A session the student has spoken in
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Rewind it to the opener, dropping the student's only message
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0);

        // List every session the owner holds
        var sessions = await service.ListAllAsync(_ownerId, Language.EN);

        // The session is still there, with nothing the student said to preview
        var listed = Assert.Single(sessions);
        Assert.Null(listed.LastStudentMessage);
    });

    /// <summary>
    /// A turn records every draft the examiner made and every call each one billed, so a reviewer can read what the
    /// guards sent back and what each step cost. A turn that ran out of revisions marks its fallback, and marks only
    /// that one: the flag describes the draft it replaced the flagged one with, not the run it came out of.
    /// Rewinding past the turn takes the drafts with it, which is the composite key's whole job — they hang off the
    /// turn rather than off the session.
    /// </summary>
    [Fact]
    public Task Continue_records_every_draft_and_its_calls()
    {
        // An examiner that leaks its way through the cap and retreats to the fallback.
        _examiner = new DraftingExaminer();

        // Run the turn and read back what it recorded.
        return RunTestAsync(async service =>
    {
        // A session whose reply took three drafts
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The drafts landed against the examiner's reply, in the order they were made
        await QueryAsync(async context =>
        {
            // Everything recorded for this session, calls included
            var attempts = await context.DefenseTurnAttempts
                .Include(attempt => attempt.Calls)
                .Where(attempt => attempt.SessionId == session.Id)
                .OrderBy(attempt => attempt.AttemptIndex)
                .ToListAsync();

            // Every draft is there, the first rejection at the front
            Assert.Equal(3, attempts.Count);
            Assert.Equal("a leaky draft.", attempts[0].Reply);
            Assert.True(attempts[0].Leaks);
            Assert.Equal("the counterexample", attempts[0].WhatLeaked);

            // The second ran under the note the leak produced, and leaked all the same
            Assert.Equal(DraftRevisionNote, attempts[1].RevisionNote);
            Assert.True(attempts[1].Leaks);

            // The completeness verdict behind each draft is saved whole: the ending on a complete solution, the
            // question on that same solution, and what the fallback's open one still owed
            Assert.Equal([true, false, false], attempts.Select(attempt => attempt.MathCloses));
            Assert.Equal([true, true, false], attempts.Select(attempt => attempt.MathComplete));
            Assert.Equal(["", "", "the whole argument"], attempts.Select(attempt => attempt.MathOwed));

            // Which left the last as the fallback, and it alone
            Assert.Equal([false, false, true], attempts.Select(attempt => attempt.IsSafeFallback));
            Assert.Equal(DraftHoldNote, attempts[2].RevisionNote);

            // Each draft carries the calls it made, attributed per step
            var call = Assert.Single(attempts[2].Calls);
            Assert.Equal(ExaminerStep.Generate, call.Step);
            Assert.Equal(DraftCallCost, call.Cost);

            // And how long it all took, per draft and per call, which is what a slow turn is traced through
            Assert.Equal(_draftDurationsMs, attempts.Select(attempt => attempt.DurationMs));
            Assert.Equal(DraftCallDurationMs, call.DurationMs);
        });

        // Rewind past the examiner's reply, dropping the turn the drafts hang off
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0);

        // The drafts went with it, rather than outliving the reply they were made for
        await QueryAsync(async context =>
            Assert.Equal(0, await context.DefenseTurnAttempts.CountAsync()));
    });
    }

    /// <summary>
    /// Deleting a session removes it and its turns, but the independent spend rows remain.
    /// </summary>
    [Fact]
    public Task Delete_removes_the_session_but_keeps_the_spend() => RunTestAsync(async service =>
    {
        // Open a session
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Delete it
        await service.DeleteAsync(_ownerId, session.Id);

        // The session and its turns are gone, but the spend record survives
        await QueryAsync(async context =>
        {
            // No sessions or turns remain
            Assert.Equal(0, await context.DefenseSessions.CountAsync());
            Assert.Equal(0, await context.DefenseTurns.CountAsync());

            // The spend row is untouched
            Assert.Equal(1, await context.DefenseSpends.CountAsync(spend => spend.UserId == _ownerId));
        });
    });

    /// <summary>
    /// A conversation argued under a graded entry can be neither rewound nor deleted: it is the record of what
    /// the student argued under their entry, so it outlives their opinion of it.
    /// </summary>
    [Fact]
    public Task A_graded_rounds_conversation_cannot_be_rewound_or_deleted() => RunTestAsync(async service =>
    {
        // Argue a problem the site hosts, which the seeded entry lets the owner do
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_problemId, "my defense"));

        // The rewind is refused
        await Assert.ThrowsAsync<DefenseGradedSessionImmutableException>(
            () => service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0));

        // The delete is refused too
        await Assert.ThrowsAsync<DefenseGradedSessionImmutableException>(
            () => service.DeleteAsync(_ownerId, session.Id));

        // The conversation is still there to be read
        Assert.Equal(1, await QueryValueAsync(context => context.DefenseSessions
            .CountAsync(candidate => candidate.Id == session.Id)));
    });

    /// <summary>
    /// Every answer carrying a whole conversation says whether the student is graded on it: the start, the next turn
    /// and the problem's history, each judged by when the conversation started.
    /// </summary>
    [Fact]
    public Task Every_answer_carrying_a_session_says_whether_it_is_graded() => RunTestAsync(async service =>
    {
        // Argue the graded problem while the owner's clock runs
        var graded = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // Which the start already says is graded
        Assert.True(graded.IsGraded);

        // The next turn
        var continued = await service.ContinueAsync(
            _ownerId, graded.Id, new ContinueDefenseRequest("more"), Language.EN);

        // Says so too
        Assert.True(continued.IsGraded);

        // The owner then hands the entry in
        await HandInOwnersEntryAsync();

        // A conversation started after that
        var late = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // Falls outside the entry, so nobody grades it
        Assert.False(late.IsGraded);

        // The problem's history, most recently active first
        var listed = await service.ListAsync(_ownerId, new ProblemTarget(_problemId));

        // Each read against when it started
        Assert.Equal(
            [(late.Id, false), (graded.Id, true)],
            listed.Select(session => (session.Id, session.IsGraded)));
    });

    /// <summary>
    /// A hint costs points while the student's graded entry is counting what they send, and not once it stops, nor on
    /// a target nobody grades.
    /// </summary>
    [Fact]
    public Task A_hint_costs_points_only_while_the_graded_entry_is_counting() => RunTestAsync(async service =>
    {
        // The graded problem, with the owner's clock running
        var problem = new ProblemTarget(_problemId);

        // A hint there costs points
        Assert.True(await service.HintCostsPointsAsync(_ownerId, problem));

        // A handout is graded by nobody
        Assert.False(await service.HintCostsPointsAsync(_ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1")));

        // The owner hands the entry in
        await HandInOwnersEntryAsync();

        // Whatever they send now counts for nothing
        Assert.False(await service.HintCostsPointsAsync(_ownerId, problem));
    });

    /// <summary>
    /// A message sent as a hint click is stored as the student's turn with the site's own line for it in the language
    /// the call is made in, and reads back marked, from the answer and from the list. A blank text and an empty photo
    /// list count as nothing.
    /// </summary>
    [Fact]
    public Task A_hint_click_is_stored_as_a_marked_turn_the_site_words_itself() => RunTestAsync(async service =>
    {
        // What the student argues
        var target = new HandoutEnvironmentTarget("handout-1", "prob-1");

        // A hint click in Czech
        var start = new DefenseSessionStart(new StartDefenseRequest(target, IsHintClick: true), Language.CS);

        // The conversation opens with it
        var started = await service.StartAsync(_ownerId, start);

        // Another click continues it, in another language, carrying a blank text and no photos
        var continued = await service.ContinueAsync(
            _ownerId,
            started.Id,
            new ContinueDefenseRequest(Content: " ", PhotoIds: [], IsHintClick: true),
            Language.SK);

        // The student's turns, as the last answer reads them back
        var studentTurns = continued.Turns.Where(turn => turn.Role == TranscriptRole.Candidate).ToList();

        // Each click says the site's line in its own call's language
        Assert.Equal(
            [
                new LocalizedCopy(Language.CS, "defense").Format("hintRequest"),
                new LocalizedCopy(Language.SK, "defense").Format("hintRequest"),
            ],
            studentTurns.Select(turn => turn.Content));

        // Both read back marked
        Assert.All(studentTurns, turn => Assert.True(turn.IsHintClick));

        // The marks are stored, and only on the student's turns
        await QueryAsync(async context =>
            Assert.Equal(
                [TranscriptRole.Candidate, TranscriptRole.Candidate],
                await context.DefenseTurns
                    .Where(turn => turn.IsHintClick)
                    .Select(turn => turn.Role)
                    .ToListAsync()));

        // The conversation read back from the history
        var listed = await service.ListAsync(_ownerId, target);

        // Which marks the same turns
        Assert.Equal(
            continued.Turns.Select(turn => turn.IsHintClick),
            listed.Single().Turns.Select(turn => turn.IsHintClick));
    });

    /// <summary>
    /// A hint click carrying text or photos is refused, whether it opens a conversation or continues one, and nothing
    /// of it is saved.
    /// </summary>
    [Fact]
    public Task A_hint_click_carrying_text_or_photos_is_refused() => RunTestAsync(async service =>
    {
        // What the student argues
        var target = new HandoutEnvironmentTarget("handout-1", "prob-1");

        // A first message that is a hint click with text of its own is refused
        await Assert.ThrowsAsync<DefenseHintClickCarriesContentException>(() => service.StartAsync(
            _ownerId,
            new DefenseSessionStart(new StartDefenseRequest(target, "typed anyway", IsHintClick: true), Language.EN)));

        // So is one carrying a photo
        await Assert.ThrowsAsync<DefenseHintClickCarriesContentException>(() => service.StartAsync(
            _ownerId,
            new DefenseSessionStart(
                new StartDefenseRequest(target, PhotoIds: [Guid.CreateVersion7()], IsHintClick: true), Language.EN)));

        // Neither started a conversation
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));

        // Open a conversation to continue
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // A later click with text of its own is refused too
        await Assert.ThrowsAsync<DefenseHintClickCarriesContentException>(() => service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("typed anyway", IsHintClick: true), Language.EN));

        // As is a later click carrying a photo
        await Assert.ThrowsAsync<DefenseHintClickCarriesContentException>(() => service.ContinueAsync(
            _ownerId,
            started.Id,
            new ContinueDefenseRequest(PhotoIds: [Guid.CreateVersion7()], IsHintClick: true),
            Language.EN));

        // Nothing was appended to the conversation
        Assert.Equal(
            started.Turns.Count,
            await QueryValueAsync(context => context.DefenseTurns.CountAsync(turn => turn.SessionId == started.Id)));
    });

    /// <summary>
    /// Every answer carrying a whole conversation says what a hint does in it: it costs points while the student's
    /// graded entry counts what they send, and is free once the entry stops and on a target nobody grades.
    /// </summary>
    [Fact]
    public Task Every_answer_carrying_a_session_says_what_a_hint_costs() => RunTestAsync(async service =>
    {
        // Argue the graded problem while the owner's clock runs
        var graded = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // The start says a hint costs points
        Assert.Equal(DefenseHint.CostsPoints, graded.Hint);

        // The graded problem
        var problem = new ProblemTarget(_problemId);

        // Its history says so too
        Assert.Equal(
            [DefenseHint.CostsPoints], (await service.ListAsync(_ownerId, problem)).Select(session => session.Hint));

        // A handout is graded by nobody
        var handout = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // So a hint there is free
        Assert.Equal(DefenseHint.Free, handout.Hint);

        // The owner hands the entry in
        await HandInOwnersEntryAsync();

        // The same conversation now counts for nothing
        Assert.Equal(
            [DefenseHint.Free], (await service.ListAsync(_ownerId, problem)).Select(session => session.Hint));
    });

    /// <summary>
    /// A hint is gone once the examiner's last reply ended the conversation, and back once the student writes again
    /// and she asks something, on the answer to the turn and on the history alike.
    /// </summary>
    [Fact]
    public Task A_hint_goes_away_when_the_examiner_ends_the_conversation_and_returns_when_she_asks_again()
    {
        // An examiner with nothing more to ask
        var examiner = new ClosingExaminer { Closes = true };
        _examiner = examiner;

        // Run the conversation against her
        return RunTestAsync(async service =>
        {
            // What the student argues
            var target = new HandoutEnvironmentTarget("handout-1", "prob-1");

            // Her first reply ends the conversation
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

            // So there is no hint to ask, in the answer and in the history
            Assert.Equal(DefenseHint.Unavailable, started.Hint);
            Assert.Equal(
                [DefenseHint.Unavailable], (await service.ListAsync(_ownerId, target)).Select(session => session.Hint));

            // Her next reply asks something
            examiner.Closes = false;

            // The student writes again
            var continued = await service.ContinueAsync(
                _ownerId, started.Id, new ContinueDefenseRequest("one more thing"), Language.EN);

            // The hint is back, free on a handout, in the answer and in the history
            Assert.Equal(DefenseHint.Free, continued.Hint);
            Assert.Equal(
                [DefenseHint.Free], (await service.ListAsync(_ownerId, target)).Select(session => session.Hint));
        });
    }

    /// <summary>
    /// A closing draft a guard sent back never went to the student, so the reply that shipped in its place decides
    /// whether the conversation is over.
    /// </summary>
    [Fact]
    public Task A_closing_draft_a_guard_sent_back_does_not_end_the_conversation()
    {
        // An examiner whose first draft closes, is sent back, and gives way to a reply that asks on
        _examiner = new DraftingExaminer();

        // Run the turn
        return RunTestAsync(async service =>
        {
            // Start a conversation in which the reply that ships asks on
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

            // So a hint can still be asked
            Assert.Equal(DefenseHint.Free, started.Hint);
        });
    }

    /// <summary>
    /// A hint click that reaches a conversation the examiner's last reply ended has no hint to ask for, so it is
    /// stored as the plain message its text says and is not marked as a hint click.
    /// </summary>
    [Fact]
    public Task A_hint_click_after_the_examiner_ended_the_conversation_is_stored_as_a_plain_message()
    {
        // An examiner with nothing more to ask
        _examiner = new ClosingExaminer { Closes = true };

        // Run the conversation against her
        return RunTestAsync(async service =>
        {
            // A conversation her first reply ends
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

            // A hint click arrives after that
            var continued = await service.ContinueAsync(
                _ownerId, started.Id, new ContinueDefenseRequest(IsHintClick: true), Language.SK);

            // The student's last message
            var click = continued.Turns.Last(turn => turn.Role == TranscriptRole.Candidate);

            // Says the site's line, and is no hint click
            Assert.Equal(new LocalizedCopy(Language.SK, "defense").Format("hintRequest"), click.Content);
            Assert.False(click.IsHintClick);
        });
    }

    /// <summary>
    /// A run its owner started while already preparing the competitions is a preparer's run, which nobody grades,
    /// so what they argued in it stays theirs to rewind and delete.
    /// </summary>
    [Fact]
    public Task A_preparers_runs_conversation_can_be_rewound_and_deleted() => RunTestAsync(async service =>
    {
        // The owner goes on MathComps' list, which is what preparing the competitions takes
        await MakeOwnerReviewerAsync();

        // And only then starts the clock on their entry
        await StartOwnersClockAtAsync(DateTimeOffset.UtcNow);

        // Argue the problem inside that run
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_problemId, "my defense"));

        // The listing reports it as nobody's to grade
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));
        Assert.False(listed.IsGraded);

        // Rewind to the examiner's opener
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0);

        // And drop it altogether
        await service.DeleteAsync(_ownerId, session.Id);

        // Which leaves nothing behind
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// Joining MathComps' list after the student's clock started leaves the run they sat for real as it was, so the
    /// conversation argued in it stays graded.
    /// </summary>
    [Fact]
    public Task A_run_sat_before_joining_the_list_stays_refused() => RunTestAsync(async service =>
    {
        // Argue the problem under the seeded entry, whose clock is already running
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_problemId, "my defense"));

        // The owner goes on MathComps' list only after that
        await MakeOwnerReviewerAsync();

        // The listing still reports the conversation as graded
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));
        Assert.True(listed.IsGraded);

        // And the delete is refused
        await Assert.ThrowsAsync<DefenseGradedSessionImmutableException>(
            () => service.DeleteAsync(_ownerId, session.Id));
    });

    /// <summary>
    /// A group's problems go public once it closes, so a student who never entered it may argue them. Nobody grades
    /// what they say, so the conversation stays theirs to rewind and delete.
    /// </summary>
    [Fact]
    public Task A_closed_competitions_conversation_without_an_entry_can_be_rewound_and_deleted() =>
        RunTestAsync(async service =>
    {
        // When the graded group closed
        var closedAt = DateTimeOffset.UtcNow.AddMinutes(-1);

        // Close the graded group then, and lift its round's embargo with it
        await QueryAsync(async context =>
        {
            // The round as it stands, with its group
            var round = await context.Rounds
                .Include(candidate => candidate.HostedGroup)
                .SingleAsync(candidate => candidate.Id == _roundId);

            // Closed a minute ago
            round.HostedGroup!.ClosesAt = closedAt;

            // And public from the same instant
            round.VisibleSince = closedAt;

            // Written down
            await context.SaveChangesAsync();
        });

        // The other user, who never entered, argues the problem
        var session = await service.StartAsync(
            _otherId, ProblemRequest(_problemId, "my defense"));

        // The listing reports it as nobody's to grade
        var listed = Assert.Single(await service.ListAllAsync(_otherId, Language.EN));
        Assert.False(listed.IsGraded);

        // Rewind to the examiner's opener
        await service.RewindAsync(_otherId, session.Id, keepThroughSequence: 0);

        // And drop it altogether
        await service.DeleteAsync(_otherId, session.Id);

        // Which leaves nothing behind
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A grade is read from what the student argued while their entry counted, so a conversation started after the
    /// clock ran out is graded by nobody and stays theirs to rewind and delete.
    /// </summary>
    [Fact]
    public Task A_conversation_started_after_the_clock_ran_out_can_be_rewound_and_deleted() =>
        RunTestAsync(async service =>
    {
        // The owner's three-hour clock started four hours ago, so it ran out an hour ago
        await StartOwnersClockAtAsync(DateTimeOffset.UtcNow.AddHours(-4));

        // Argue the problem now
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_problemId, "my defense"));

        // The listing reports it as nobody's to grade
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));
        Assert.False(listed.IsGraded);

        // Rewind to the examiner's opener
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0);

        // And drop it altogether
        await service.DeleteAsync(_ownerId, session.Id);

        // Which leaves nothing behind
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A reviewer's conversation about a proposal stays the proposal's while the problem sits in a paper whose group
    /// has not opened: the selection still holds the problem, so the conversation goes by the proposal's number and
    /// working name, and grades nobody.
    /// </summary>
    [Fact]
    public Task A_reviewers_conversation_stays_the_proposals_while_its_paper_has_not_opened() =>
        RunTestAsync(async service =>
    {
        // The owner reviews the proposals, which takes their address on the MathComps organization's list
        await MakeOwnerReviewerAsync();

        // The owner's conversation about the problem while it sits in the pool
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_proposedProblemId, "my defense"));

        // A board then takes the problem into a paper whose group opens tomorrow
        await MoveProposalIntoPaperAsync(DateTimeOffset.UtcNow.AddDays(1));

        // Listing the owner's conversations
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));

        // Which still names it by the proposal filing its problem
        Assert.Equal(
            new NamedProposalTarget(
                _proposedProblemId, Organization.MathCompsSlug, "mathcomps-proposals-1", 21, "Proposal 21"),
            listed.Target);

        // And reports it as nobody's to grade
        Assert.False(listed.IsGraded);

        // So the owner can drop it
        await service.DeleteAsync(_ownerId, session.Id);

        // Which leaves nothing behind
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// Once the paper's group opens, a reviewer's conversation about the proposal goes by the competition that set
    /// it, as everything else about the problem does. The reviewer holds no entry into the paper's round, so nobody
    /// grades it.
    /// </summary>
    [Fact]
    public Task A_reviewers_conversation_goes_by_its_competition_once_its_paper_opens() =>
        RunTestAsync(async service =>
    {
        // The owner reviews the proposals, which takes their address on the MathComps organization's list
        await MakeOwnerReviewerAsync();

        // The owner's conversation about the problem while it sits in the pool
        await service.StartAsync(_ownerId, ProblemRequest(_proposedProblemId, "my defense"));

        // A board took the problem into a paper whose group opened yesterday
        await MoveProposalIntoPaperAsync(DateTimeOffset.UtcNow.AddDays(-1));

        // Listing the owner's conversations
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));

        // Which names the problem by its competition now
        var target = Assert.IsType<NamedCompetitionTarget>(listed.Target);
        Assert.Equal(_proposedProblemId, target.ProblemId);

        // And still reports it as nobody's to grade
        Assert.False(listed.IsGraded);
    });

    /// <summary>
    /// A practice round grades nobody, so what the student argued in it protects nothing and stays theirs to take
    /// back: both the rewind and the delete go through, and the listing says so before either is pressed.
    /// </summary>
    [Fact]
    public Task A_practice_rounds_conversation_can_be_rewound_and_deleted() => RunTestAsync(async service =>
    {
        // Argue a problem set in the round whose group never closes
        var session = await service.StartAsync(
            _ownerId, ProblemRequest(_practiceProblemId, "my defense"));

        // The listing reports the conversation as nobody's to grade, so the surface offers the controls at all
        var listed = Assert.Single(await service.ListAllAsync(_ownerId, Language.EN));
        Assert.False(listed.IsGraded);

        // Rewind to the examiner's opener
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 0);

        // Which leaves the opener alone, everything said after it dropped
        Assert.Equal(1, await QueryValueAsync(context => context.DefenseTurns
            .CountAsync(turn => turn.SessionId == session.Id)));

        // And drop the conversation itself
        await service.DeleteAsync(_ownerId, session.Id);

        // Which is gone from the database
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions
            .CountAsync(candidate => candidate.Id == session.Id)));
    });

    /// <summary>
    /// A session defends one thing and the database is what says so: a second target row for a session that
    /// already has one is refused, rather than left to the writing code to remember.
    /// </summary>
    [Fact]
    public Task A_session_cannot_defend_two_things_at_once() => RunTestAsync(async service =>
    {
        // A conversation about a handout environment
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Pointing the same conversation at a problem as well
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(async context =>
        {
            // A second target row for the conversation
            context.ProblemDefenses.Add(new ProblemDefense
            {
                DefenseSessionId = session.Id,
                ProblemId = _problemId,
            });

            // Commit the second target
            await context.SaveChangesAsync();
        }));

        // Refused by the key the target rows point at the session by, which carries the kind
        var violation = Assert.IsType<PostgresException>(refused.InnerException);
        Assert.Equal("fk_problem_defenses_defense_sessions_defense_session_id_target", violation.ConstraintName);

        // The second target never landed
        Assert.Equal(0, await QueryValueAsync(context => context.ProblemDefenses.CountAsync()));
    });

    /// <summary>
    /// A student with no entry cannot open a conversation about an embargoed problem, which is the gate the whole
    /// embargo rests on: the statement and the reference both ride back in the answer.
    /// </summary>
    [Fact]
    public Task A_problem_cannot_be_argued_without_an_entry() => RunTestAsync(async service =>
        // The other user never entered
        await Assert.ThrowsAsync<HostedEntryRequiredException>(
            () => service.StartAsync(
                _otherId, ProblemRequest(_problemId, "let me in"))));

    /// <summary>
    /// A session belonging to another user is treated as absent on both continue and delete.
    /// </summary>
    [Fact]
    public Task Another_users_session_is_not_found() => RunTestAsync(async service =>
    {
        // The owner opens a session
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // The other user can neither continue, rewind, nor delete it
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.ContinueAsync(_otherId, session.Id, new ContinueDefenseRequest("sneaking in"), Language.EN));
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.RewindAsync(_otherId, session.Id, 0));
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.DeleteAsync(_otherId, session.Id));
    });

    /// <summary>
    /// An id matching no session at all reads as absent on continue, rewind, and delete — a different branch from
    /// the wrong-owner case, since delete distinguishes the two only by how many rows its statement removed.
    /// </summary>
    [Fact]
    public Task A_session_that_never_existed_is_not_found() => RunTestAsync(async service =>
    {
        // An id no session was ever minted under
        var missingId = Guid.CreateVersion7();

        // Every operation that names a session treats it as absent
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.ContinueAsync(_ownerId, missingId, new ContinueDefenseRequest("into the void"), Language.EN));
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.RewindAsync(_ownerId, missingId, 0));
        await Assert.ThrowsAsync<DefenseSessionNotFoundException>(
            () => service.DeleteAsync(_ownerId, missingId));
    });

    /// <summary>
    /// Anchor rows are minted once and reused. Defending the same environment twice must not mint a second row for
    /// it, and a second environment must hang off the handout row already there rather than a duplicate of it.
    /// </summary>
    [Fact]
    public Task Repeated_starts_reuse_the_handout_and_environment_anchors() => RunTestAsync(async service =>
    {
        // Two defenses of the same environment, then one of a second environment in the same handout
        await service.StartAsync(_ownerId, Request("prob-1", "first go"));
        await service.StartAsync(_ownerId, Request("prob-1", "second go"));
        await service.StartAsync(_ownerId, Request("prob-2", "a different problem"));

        // The handout was anchored once and reused by all three
        Assert.Equal(1, await QueryValueAsync(context => context.Handouts.CountAsync()));

        // And each distinct environment exactly once
        Assert.Equal(2, await QueryValueAsync(context => context.HandoutEnvironments.CountAsync()));
    });

    /// <summary>
    /// Rewinding to an examiner turn drops every later turn, leaving a contiguous prefix; a following continue then
    /// appends cleanly (no clash with the (session, sequence) unique index) and the freed turn budget lets it through.
    /// </summary>
    [Fact]
    public Task Rewind_truncates_and_lets_the_conversation_continue() => RunTestAsync(async service =>
    {
        // Open a session with the student's first message
        var session = await service.StartAsync(_ownerId, Request("prob-1", "first"));

        // Continue it to the two-message cap: opener, student, examiner, student, examiner
        await service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second"), Language.EN);

        // Rewind to the first examiner reply, dropping the second student turn and its reply
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 2);

        // Only the contiguous 0..2 prefix survives
        await QueryAsync(async context =>
        {
            // The session's turns in sequence order
            var turns = await context.DefenseTurns
                .Where(turn => turn.SessionId == session.Id)
                .OrderBy(turn => turn.Sequence)
                .ToListAsync();

            // The tail is gone and the kept sequences stay contiguous
            Assert.Equal([0, 1, 2], turns.Select(turn => turn.Sequence));
            Assert.Equal(
                [TranscriptRole.Examiner, TranscriptRole.Candidate, TranscriptRole.Examiner],
                turns.Select(turn => turn.Role));
        });

        // Continuing again lands the next student turn at sequence 3 without colliding, and the rewind freed the
        // turn budget that the pre-rewind conversation had already exhausted
        var continued = await service.ContinueAsync(
            _ownerId, session.Id, new ContinueDefenseRequest("redo"), Language.EN);

        // The redone turn is appended after the kept prefix
        Assert.Equal(
            [
                TranscriptRole.Examiner, TranscriptRole.Candidate, TranscriptRole.Examiner,
                TranscriptRole.Candidate, TranscriptRole.Examiner,
            ],
            continued.Turns.Select(turn => turn.Role));

        // The new student turn holds what was sent the second time
        Assert.Equal("redo", continued.Turns[3].Content);
    });

    /// <summary>
    /// Rewinding to the conversation's already-last examiner turn is a harmless no-op — nothing is deleted.
    /// </summary>
    [Fact]
    public Task Rewind_to_the_last_examiner_turn_deletes_nothing() => RunTestAsync(async service =>
    {
        // A fresh three-turn session, whose last turn (sequence 2) is the examiner's reply
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Rewind to that last examiner turn
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 2);

        // All three turns remain
        Assert.Equal(3, await QueryValueAsync(context =>
            context.DefenseTurns.CountAsync(turn => turn.SessionId == session.Id)));
    });

    /// <summary>
    /// A rewind whose cut point is out of range, or lands on a student turn, is refused and changes nothing.
    /// </summary>
    [Fact]
    public Task Rewind_to_an_invalid_target_is_refused() => RunTestAsync(async service =>
    {
        // A three-turn session: examiner(0), student(1), examiner(2)
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // A sequence past the last turn has no row to keep
        await Assert.ThrowsAsync<DefenseRewindTargetException>(
            () => service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 99));

        // Keeping through the student turn would leave the conversation awaiting the examiner, not the student
        await Assert.ThrowsAsync<DefenseRewindTargetException>(
            () => service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 1));

        // Both refusals left the conversation intact
        Assert.Equal(3, await QueryValueAsync(context =>
            context.DefenseTurns.CountAsync(turn => turn.SessionId == session.Id)));
    });

    /// <summary>
    /// A message over the length cap is refused before any turn is created.
    /// </summary>
    [Fact]
    public Task Over_length_message_is_refused() => RunTestAsync(async service =>
    {
        // A message past the 100-char cap
        var tooLong = new string('x', 101);

        // Starting with it is refused
        await Assert.ThrowsAsync<DefenseMessageTooLongException>(
            () => service.StartAsync(_ownerId, Request("prob-1", tooLong)));

        // Nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A start that omits the target entirely is a bad request, not a server fault: the field arrives null through
    /// JSON, and dereferencing it would surface as a 500 instead of the refusal every other missing field gets.
    /// </summary>
    [Fact]
    public Task Missing_target_is_refused() => RunTestAsync(async service =>
    {
        // A start whose target never made it through the wire
        var start = new DefenseSessionStart(new StartDefenseRequest(null!, "my defense"), Language.EN);

        // Starting with it is refused the same way a blank field is
        await Assert.ThrowsAsync<DefenseMessageEmptyException>(
            () => service.StartAsync(_ownerId, start));

        // Nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A problem target whose id never arrived is refused as the missing field it is. The binder writes an empty
    /// Guid for a field the request left out, so nothing further along sees a null to complain about, and without
    /// this the caller would be told the problem was not found rather than that they had failed to name one.
    /// </summary>
    [Fact]
    public Task A_problem_target_with_no_id_is_refused() => RunTestAsync(async service =>
    {
        // A target of the right shape naming nothing
        var start = new DefenseSessionStart(
            new StartDefenseRequest(new ProblemTarget(Guid.Empty), "my defense"), Language.EN);

        // Starting with that target is refused the same way omitting one altogether is
        await Assert.ThrowsAsync<DefenseMessageEmptyException>(
            () => service.StartAsync(_ownerId, start));

        // Nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A start naming an environment the site has no content for is refused, and costs nothing: the lookup happens
    /// before the examiner runs, so a caller can't spend the model's budget on a problem that doesn't exist.
    /// </summary>
    [Fact]
    public Task Unknown_problem_is_refused() => RunTestAsync(async service =>
    {
        // An environment the published content doesn't carry
        _content.UnknownEnvironmentIds.Add("prob-gone");

        // Starting against it is refused
        await Assert.ThrowsAsync<DefenseContentNotFoundException>(
            () => service.StartAsync(_ownerId, Request("prob-gone", "my defense")));

        // No session, and no spend either
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSpends.CountAsync()));
    });

    /// <summary>
    /// A handout content id longer than its anchor column is refused up front. The two ids have different caps, so
    /// a length that clears the environment half would still be too long to store as a handout id.
    /// </summary>
    [Fact]
    public Task Over_length_handout_content_id_is_refused() => RunTestAsync(async service =>
    {
        // Past the 30-char handout cap, but well inside the 200-char environment one
        var tooLong = new string('x', 31);

        // Starting against it is refused rather than failing the write
        await Assert.ThrowsAsync<DefenseMessageTooLongException>(
            () => service.StartAsync(_ownerId, Request("prob-1", "my defense", handoutContentId: tooLong)));

        // No anchor row was minted for it either
        Assert.Equal(0, await QueryValueAsync(context => context.Handouts.CountAsync()));
    });

    /// <summary>
    /// A blank message is refused before any turn is created, on both start and continue.
    /// </summary>
    [Fact]
    public Task Blank_message_is_refused() => RunTestAsync(async service =>
    {
        // Starting with a whitespace-only message is refused
        await Assert.ThrowsAsync<DefenseMessageEmptyException>(
            () => service.StartAsync(_ownerId, Request("prob-1", "   ")));

        // Nothing was written for the rejected start
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));

        // A real session, so continue has something to reject against
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Continuing it with an empty message is refused too
        await Assert.ThrowsAsync<DefenseMessageEmptyException>(
            () => service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest(""), Language.EN));
    });

    /// <summary>
    /// A continue past the student-message cap is refused, the cap here being the configured two.
    /// </summary>
    [Fact]
    public Task Continue_past_the_message_cap_is_refused() => RunTestAsync(async service =>
    {
        // Start the session — the first student message
        var session = await service.StartAsync(_ownerId, Request("prob-1", "first"));

        // Continue once more, reaching the cap of two
        await service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second"), Language.EN);

        // A third student message is over the cap
        await Assert.ThrowsAsync<DefenseMessageLimitException>(
            () => service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("third"), Language.EN));
    });

    /// <summary>
    /// A message carries the photos it was sent with in the order they were sent, and every answer carrying the
    /// conversation links each photo and each drawing cut out of it, while the examiner's turns carry none. The pages
    /// go out in an order of their own and a page's drawings are read in one, so neither can be told from when it was
    /// read.
    /// </summary>
    [Fact]
    public Task A_message_carries_its_photos_and_every_answer_links_them() => RunTestAsync(async service =>
    {
        // Three of the owner's photos, read in this order, the first with two drawings and the last with one
        var (first, second, third) = await QueryValueAsync(async context =>
        {
            // The owner's photos
            DefensePhoto[] photos =
            [
                DefenseSeed.NewPhoto(_ownerId, drawings: 2),
                DefenseSeed.NewPhoto(_ownerId, drawings: 0),
                DefenseSeed.NewPhoto(_ownerId, drawings: 1),
            ];

            // The first page's drawings read the other way round from how they were cut
            photos[0].Crops.First().Position = 1;
            photos[0].Crops.Last().Position = 0;

            // Stage the photos
            context.DefensePhotos.AddRange(photos);

            // Commit them
            await context.SaveChangesAsync();

            // Keep each drawing's file in the store
            await DefenseSeed.StoreCropFilesAsync(_store, photos);

            // Hand them back
            return (photos[0], photos[1], photos[2]);
        });

        // The first message goes out with the third page ahead of the first
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense", [third.Id, first.Id]));

        // The next one with the second page
        var continued = await service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("my next point", [second.Id]), Language.EN);

        // The conversation as its history reads it back
        var listed = await service.ListAsync(_ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1"));

        // The first message's pages in the order sent, each followed by its drawings in reading order
        IReadOnlyList<(Guid, string)> opening =
        [
            .. Linked(third.Id, third.Crops.Single().Id),
            .. Linked(first.Id, first.Crops.Last().Id, first.Crops.First().Id),
        ];

        // The next message's one page, which no drawing came out of
        var next = Linked(second.Id);

        // The start links the first message's pages and drawings
        Assert.Equal(opening, LinksOf(started.Turns[1]));

        // The continue reads the first message's links back from the conversation, beside the next message's
        Assert.Equal(opening, LinksOf(continued.Turns[1]));
        Assert.Equal(next, LinksOf(continued.Turns[3]));

        // The history holds the one conversation
        var session = Assert.Single(listed);

        // Linking both messages' photos the same way
        Assert.Equal(opening, LinksOf(session.Turns[1]));
        Assert.Equal(next, LinksOf(session.Turns[3]));

        // The examiner's turns carry no photos in any of the answers
        Assert.All(
            [.. started.Turns, .. continued.Turns, .. session.Turns],
            turn => Assert.True(turn.Role == TranscriptRole.Candidate || turn.Photos.Count == 0));
    });

    /// <summary>
    /// The examiner reads each message with the drawings cut out of the photos it went out with, on the turn answering
    /// it and on every later one: the pages in the order sent, each page's drawings in the order its reading lists
    /// them. Her own turns carry none.
    /// </summary>
    [Fact]
    public Task The_examiner_reads_each_message_with_its_drawings()
    {
        // The suite's own examiner, keeping what each turn is run over
        var recording = new RecordingExaminer(_examiner);
        _examiner = recording;

        // Send two messages with photos and read what the examiner was handed
        return RunTestAsync(async service =>
        {
            // Three of the owner's photos, read in this order, the first with two drawings and the others with one
            var (first, second, third) = await QueryValueAsync(async context =>
            {
                // The owner's photos
                DefensePhoto[] photos =
                [
                    DefenseSeed.NewPhoto(_ownerId, drawings: 2),
                    DefenseSeed.NewPhoto(_ownerId, drawings: 1),
                    DefenseSeed.NewPhoto(_ownerId, drawings: 1),
                ];

                // The first page's drawings read the other way round from how they were cut
                photos[0].Crops.First().Position = 1;
                photos[0].Crops.Last().Position = 0;

                // Stage the photos
                context.DefensePhotos.AddRange(photos);

                // Commit them
                await context.SaveChangesAsync();

                // Keep each drawing's file in the store
                await DefenseSeed.StoreCropFilesAsync(_store, photos);

                // Hand them back
                return (photos[0], photos[1], photos[2]);
            });

            // The first message goes out with the third page ahead of the first
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense", [third.Id, first.Id]));

            // The next one with the second page
            await service.ContinueAsync(
                _ownerId, started.Id, new ContinueDefenseRequest("my next point", [second.Id]), Language.EN);

            // The first message's drawings: the third page's, then the first page's in the order read
            Guid[] opening = [third.Crops.Single().Id, first.Crops.Last().Id, first.Crops.First().Id];

            // The conversation the first message was answered over
            var answeringFirst = recording.Inputs[0].Transcript.Turns;

            // The first message carries its drawings on the turn answering it
            Assert.Equal(opening, answeringFirst[1].Crops.Select(crop => new Guid(crop!)));

            // The conversation the next message was answered over
            var answeringNext = recording.Inputs[1].Transcript.Turns;

            // The first message's drawings, read back from the conversation
            Assert.Equal(opening, answeringNext[1].Crops.Select(crop => new Guid(crop!)));

            // The next message's own drawing
            Assert.Equal([second.Crops.Single().Id], answeringNext[3].Crops.Select(crop => new Guid(crop!)));

            // Her turns carry none
            Assert.All([answeringFirst[0], answeringNext[0], answeringNext[2]], turn => Assert.Empty(turn.Crops));
        });
    }

    /// <summary>
    /// A message may carry as many photos as the cap of three, and one carrying more is refused before any is looked
    /// up, whether it opens the conversation or continues it. The ids name nothing, so a message the cap lets through
    /// is refused as a missing photo instead.
    /// </summary>
    [Fact]
    public Task A_message_is_held_to_the_photo_cap() => RunTestAsync(async service =>
    {
        // Three photos, as many as the cap allows
        IReadOnlyList<Guid> atCap = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];

        // An opening message carrying them gets past the cap to the lookup
        await Assert.ThrowsAsync<DefensePhotoNotFoundException>(
            () => service.StartAsync(_ownerId, Request("prob-1", "my defense", atCap)));

        // Four photos, one past the cap
        IReadOnlyList<Guid> photoIds = [.. atCap, Guid.CreateVersion7()];

        // An opening message carrying them is refused
        await Assert.ThrowsAsync<DefenseTooManyPhotosException>(
            () => service.StartAsync(_ownerId, Request("prob-1", "my defense", photoIds)));

        // A conversation opened without them
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Refuses a later message carrying them too
        await Assert.ThrowsAsync<DefenseTooManyPhotosException>(
            () => service.ContinueAsync(
                _ownerId, session.Id, new ContinueDefenseRequest("more", photoIds), Language.EN));
    });

    /// <summary>
    /// A message naming a photo it can't carry is refused, and nothing of it is saved or paid for: a photo that isn't
    /// there, another student's, one already sent with a message, and one named twice.
    /// </summary>
    /// <param name="photo">Which photo the message names.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("another student's")]
    [InlineData("already sent")]
    [InlineData("named twice")]
    public Task A_photo_a_message_cannot_carry_is_refused(string photo) => RunTestAsync(async service =>
    {
        // A photo of the owner's still to send, one the owner opens a conversation with, and the other student's
        var (unsent, sent, theirs) = await QueryValueAsync(async context =>
        {
            // The two students' photos
            DefensePhoto[] photos =
            [
                DefenseSeed.NewPhoto(_ownerId, drawings: 1),
                DefenseSeed.NewPhoto(_ownerId, drawings: 1),
                DefenseSeed.NewPhoto(_otherId, drawings: 1),
            ];

            // Stage the photos
            context.DefensePhotos.AddRange(photos);

            // Commit them
            await context.SaveChangesAsync();

            // Keep each drawing's file in the store
            await DefenseSeed.StoreCropFilesAsync(_store, photos);

            // Hand back their ids
            return (photos[0].Id, photos[1].Id, photos[2].Id);
        });

        // The conversation the owner opens, sending the one photo
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense", [sent]));

        // The photos the next message names
        IReadOnlyList<Guid> photoIds = photo switch
        {
            // Each case's photos
            "missing" => [Guid.CreateVersion7()],
            "another student's" => [theirs],
            "already sent" => [sent],
            "named twice" => [unsent, unsent],

            _ => throw new ArgumentOutOfRangeException(nameof(photo), photo, "Unknown photo"),
        };

        // The message is refused
        await Assert.ThrowsAsync<DefensePhotoNotFoundException>(
            () => service.ContinueAsync(
                _ownerId, session.Id, new ContinueDefenseRequest("more", photoIds), Language.EN));

        // Nothing of it was saved, and nothing was spent on it
        await QueryAsync(async context =>
        {
            // The conversation still ends on her first reply
            Assert.Equal(3, await context.DefenseTurns.CountAsync(turn => turn.SessionId == session.Id));

            // Only the opening turn was paid for
            Assert.Equal(1, await context.DefenseSpends.CountAsync(spend => spend.UserId == _ownerId));
        });
    });

    /// <summary>
    /// Rewinding past a message frees the photos it went out with, so they can go out again with the message that
    /// replaces it, while the messages kept keep theirs.
    /// </summary>
    [Fact]
    public Task Rewinding_past_a_message_frees_its_photos() => RunTestAsync(async service =>
    {
        // Two of the owner's photos
        var (first, second) = await QueryValueAsync(async context =>
        {
            // The owner's photos
            DefensePhoto[] photos =
                [DefenseSeed.NewPhoto(_ownerId, drawings: 0), DefenseSeed.NewPhoto(_ownerId, drawings: 0)];

            // Stage the photos
            context.DefensePhotos.AddRange(photos);

            // Commit them
            await context.SaveChangesAsync();

            // Hand back their ids
            return (photos[0].Id, photos[1].Id);
        });

        // A conversation opened with the first
        var session = await service.StartAsync(_ownerId, Request("prob-1", "first", [first]));

        // Continued with the second
        await service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second", [second]), Language.EN);

        // Rewound to her first reply, dropping the second message
        await service.RewindAsync(_ownerId, session.Id, keepThroughSequence: 2);

        // The second photo as the rewind left it
        var freed = await QueryValueAsync(context => context.DefensePhotos.SingleAsync(photo => photo.Id == second));

        // It belongs to no message and holds no place among any message's photos
        Assert.Null(freed.TurnId);
        Assert.Null(freed.Position);

        // The message taking its place goes out with the second photo again
        var redone = await service.ContinueAsync(
            _ownerId, session.Id, new ContinueDefenseRequest("redo", [second]), Language.EN);

        // The redone message carries the second photo
        Assert.Equal([second], redone.Turns[3].Photos.Select(photo => photo.Id));

        // The first message still carries the first
        Assert.Equal([first], redone.Turns[1].Photos.Select(photo => photo.Id));
    });

    /// <summary>
    /// Rewinding one conversation frees only the photos its own dropped messages went out with, so the student's
    /// other conversations keep theirs.
    /// </summary>
    [Fact]
    public Task Rewinding_one_conversation_leaves_anothers_photos() => RunTestAsync(async service =>
    {
        // Two of the owner's photos
        var (rewoundId, keptId) = await QueryValueAsync(async context =>
        {
            // The owner's photos
            DefensePhoto[] photos =
                [DefenseSeed.NewPhoto(_ownerId, drawings: 0), DefenseSeed.NewPhoto(_ownerId, drawings: 0)];

            // Stage the photos
            context.DefensePhotos.AddRange(photos);

            // Commit them
            await context.SaveChangesAsync();

            // Hand back their ids
            return (photos[0].Id, photos[1].Id);
        });

        // A conversation opened with the first photo
        var rewound = await service.StartAsync(_ownerId, Request("prob-1", "first", [rewoundId]));

        // Another conversation opened with the second photo
        var other = await service.StartAsync(_ownerId, Request("prob-2", "second", [keptId]));

        // The first rewound to her opening, dropping the message its photo went out with
        await service.RewindAsync(_ownerId, rewound.Id, keepThroughSequence: 0);

        // The second photo as the rewind left it
        var kept = await QueryValueAsync(context => context.DefensePhotos.SingleAsync(photo => photo.Id == keptId));

        // It still holds its message and its place there
        Assert.Equal(other.Turns[1].Id, kept.TurnId);
        Assert.Equal(0, kept.Position);
    });

    /// <summary>
    /// Deleting a conversation keeps the photos its messages went out with, freed so they can go out again.
    /// </summary>
    [Fact]
    public Task Deleting_a_conversation_frees_its_photos() => RunTestAsync(async service =>
    {
        // One of the owner's photos
        var photoId = await QueryValueAsync(async context =>
        {
            // The owner's photo
            var photo = DefenseSeed.NewPhoto(_ownerId, drawings: 0);

            // Stage the photo
            context.DefensePhotos.Add(photo);

            // Commit it
            await context.SaveChangesAsync();

            // Hand back its id
            return photo.Id;
        });

        // A conversation opened with it
        var session = await service.StartAsync(_ownerId, Request("prob-1", "first", [photoId]));

        // The conversation deleted
        await service.DeleteAsync(_ownerId, session.Id);

        // The photo as the deletion left it
        var freed = await QueryValueAsync(context => context.DefensePhotos.SingleAsync(photo => photo.Id == photoId));

        // It belongs to no message and holds no place among any message's photos
        Assert.Null(freed.TurnId);
        Assert.Null(freed.Position);
    });

    /// <summary>
    /// A user already at their spend ceiling is refused before the engine runs, and the seeded spend counts even from
    /// a session that no longer exists.
    /// </summary>
    [Fact]
    public Task Over_spend_ceiling_is_refused() => RunTestAsync(async service =>
    {
        // Seed spend that meets the ceiling, unattached to any session
        await SeedSpendAtCeilingAsync();

        // Starting a turn is refused
        await Assert.ThrowsAsync<DefenseSpendLimitException>(
            () => service.StartAsync(_ownerId, Request("prob-1", "my defense")));

        // And refused early enough that no conversation was created
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// A student competing runs past the ceiling while their clock runs: the conversation opens and carries on with
    /// the day's allowance already spent. The turn's cost is still recorded, marked as outside the ceiling. What
    /// changes is what the ceiling reaches, not what the ledger holds.
    /// </summary>
    [Fact]
    public Task The_spend_ceiling_does_not_reach_a_competition_conversation() => RunTestAsync(async service =>
    {
        // Spend that meets the ceiling, the way a morning on handouts leaves it
        await SeedSpendAtCeilingAsync();

        // The competition conversation opens all the same
        var session = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

        // And carries on, which is the turn a student mid-entry would otherwise lose
        await service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second"), Language.EN);

        // Both turns billed on top of the seeded row
        Assert.Equal(
            1.00m + (2 * TurnCost),
            await QueryValueAsync(context => context.DefenseSpends.SumAsync(spend => spend.Cost)));

        // But marked as outside the ceiling, so neither is weighed against it
        Assert.Equal(
            2,
            await QueryValueAsync(context => context.DefenseSpends
                .CountAsync(spend => !spend.CountsAgainstCeiling)));
    });

    /// <summary>
    /// A row already marked as outside the ceiling is not summed into it later, so an exempt morning cannot lock
    /// a student out of their handout practice that afternoon.
    /// </summary>
    [Fact]
    public Task A_competitions_spend_is_not_weighed_against_a_later_handout() => RunTestAsync(async service =>
    {
        // Seed spend from a competition turn that meets the ceiling on its own
        await QueryAsync(async context =>
        {
            // A row the ceiling never reached
            context.DefenseSpends.Add(DefenseSeed.NewSpend(
                _ownerId, 1.00m, countsAgainstCeiling: false, DateTimeOffset.UtcNow));

            // Commit the seeded spend
            await context.SaveChangesAsync();
        });

        // The student's handout practice goes ahead all the same
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // With the conversation written down under the id that came back
        Assert.Single(await QueryValueAsync(context => context.DefenseSessions
            .Where(candidate => candidate.Id == session.Id)
            .ToListAsync()));
    });

    /// <summary>
    /// The exemption is bought with an entry, not with the problem being one a group set. A group's problems go
    /// public the moment it closes, so a reader who never sat it is held to the ceiling like anybody else.
    /// Otherwise every past competition would be an unmetered examiner for anyone who signs up.
    /// </summary>
    [Fact]
    public Task The_spend_ceiling_reaches_a_competition_problem_nobody_entered() => RunTestAsync(async service =>
    {
        // Lift the round's embargo, the way its group closing does, so the problem is open to everybody
        await QueryAsync(async context =>
        {
            // The round as it stands
            var round = await context.Rounds.SingleAsync(candidate => candidate.Id == _roundId);

            // Its problems public, while the group that set them still owns it
            round.VisibleSince = DateTimeOffset.UtcNow.AddDays(-1);

            // Written down
            await context.SaveChangesAsync();
        });

        // The other user, who never entered, is at the ceiling
        await SeedSpendAtCeilingAsync(_otherId);

        // And is refused, the open problem notwithstanding
        await Assert.ThrowsAsync<DefenseSpendLimitException>(
            () => service.StartAsync(_otherId, ProblemRequest(_problemId, "my defense")));

        // Nothing was written for the refused start
        Assert.Equal(0, await QueryValueAsync(context => context.DefenseSessions.CountAsync()));
    });

    /// <summary>
    /// The exemption lasts only while the student's clock runs. A student back on the competition's problems after
    /// their clock ran out is weighed against the ceiling like anybody practising, or a past competition would be an
    /// unmetered examiner for everybody who once sat it.
    /// </summary>
    [Fact]
    public Task The_spend_ceiling_reaches_a_competition_problem_once_the_clock_ran_out() =>
        RunTestAsync(async service =>
        {
            // The owner's three-hour clock started four hours ago, so it ran out an hour ago
            await StartOwnersClockAtAsync(DateTimeOffset.UtcNow.AddHours(-4));

            // Argue the problem now
            await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

            // The turn's one spend row is weighed against the ceiling
            Assert.True(await QueryValueAsync(context => context.DefenseSpends
                .Select(spend => spend.CountsAgainstCeiling)
                .SingleAsync()));
        });

    /// <summary>
    /// Each turn is judged on its own, never by when its conversation started. A conversation begun mid-competition is
    /// spared while the clock runs, and once the student hands in, their next message is weighed against the ceiling.
    /// </summary>
    [Fact]
    public Task A_competition_conversation_meets_the_ceiling_once_the_entry_is_handed_in() =>
        RunTestAsync(async service =>
        {
            // A conversation begun while the owner's clock runs
            var session = await service.StartAsync(_ownerId, ProblemRequest(_problemId, "my defense"));

            // The owner hands the entry in
            await HandInOwnersEntryAsync();

            // Spend that meets the ceiling
            await SeedSpendAtCeilingAsync();

            // The next message is refused
            await Assert.ThrowsAsync<DefenseSpendLimitException>(
                () => service.ContinueAsync(_ownerId, session.Id, new ContinueDefenseRequest("second"), Language.EN));
        });

    /// <summary>
    /// The practice group never closes, so its entry spares nothing, even while its clock runs. A practice group
    /// hands its entry out again and again, so sparing it would leave the examiner unmetered for anybody who keeps
    /// re-entering.
    /// </summary>
    [Fact]
    public Task The_spend_ceiling_reaches_a_practice_conversation() => RunTestAsync(async service =>
    {
        // Spend that meets the ceiling
        await SeedSpendAtCeilingAsync();

        // The practice conversation is refused, its clock running notwithstanding
        await Assert.ThrowsAsync<DefenseSpendLimitException>(
            () => service.StartAsync(_ownerId, ProblemRequest(_practiceProblemId, "my defense")));
    });

    /// <summary>
    /// Spend stamped before today's UTC midnight is outside the daily window, so a user whose only spend is
    /// yesterday's can still start a turn even when it meets the ceiling.
    /// </summary>
    [Fact]
    public Task Spend_from_before_today_does_not_count_against_the_ceiling() => RunTestAsync(async service =>
    {
        // A spend at the ceiling, but stamped a second before today's midnight
        await QueryAsync(async context =>
        {
            // One row's worth of yesterday's spend
            context.DefenseSpends.Add(DefenseSeed.NewSpend(
                _ownerId, 1.00m, countsAgainstCeiling: true,
                new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero) - TimeSpan.FromSeconds(1)));

            // Commit the seeded spend
            await context.SaveChangesAsync();
        });

        // Start a turn with the whole ceiling's worth of spend already on the books
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Yesterday sits outside today's window, so none of it counted and the turn ran
        Assert.NotEmpty(session.Turns);
    });

    /// <summary>
    /// The ceiling weighs each user's own spend alone, so another user at the ceiling doesn't stop a turn.
    /// </summary>
    [Fact]
    public Task Another_users_spend_does_not_count_against_the_ceiling() => RunTestAsync(async service =>
    {
        // The other user is at the ceiling
        await SeedSpendAtCeilingAsync(_otherId);

        // The owner starts a turn
        var session = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Which ran, nothing of the other user's spend weighed against it
        Assert.NotEmpty(session.Turns);
    });

    /// <summary>
    /// Two concurrent starts for one user just under the spend ceiling can't both slip through: the turn gate
    /// serializes them, so the second sees the first's committed spend and is refused. Without the gate, both
    /// would clear the check
    /// against the same pre-write total and both would open a session.
    /// </summary>
    [Fact]
    public Task Concurrent_turns_for_one_user_are_serialized_by_the_spend_gate() => RunTestAsync(async service =>
    {
        // Seed spend one turn short of the 1.00 ceiling, so exactly one more turn fits before it's reached
        await QueryAsync(async context =>
        {
            // A spend row one turn short of the ceiling
            context.DefenseSpends.Add(DefenseSeed.NewSpend(
                _ownerId, 0.99m, countsAgainstCeiling: true, DateTimeOffset.UtcNow));

            // Commit the seeded spend
            await context.SaveChangesAsync();
        });

        // Fire two starts for the same user at once, capturing which cleared the ceiling and which was refused
        var outcomes = await Task.WhenAll(
            AttemptStartAsync(service, "one"),
            AttemptStartAsync(service, "two"));

        // Exactly one got through; the other was refused by the ceiling the first turn's spend pushed it to
        Assert.Equal(1, outcomes.Count(started => started));

        // And the stored state matches
        await QueryAsync(async context =>
        {
            // Only the one that got through opened a conversation
            Assert.Equal(1, await context.DefenseSessions.CountAsync());

            // Whose turn left a second spend row on top of the seeded one
            Assert.Equal(2, await context.DefenseSpends.CountAsync(spend => spend.UserId == _ownerId));
        });
    });

    /// <summary>
    /// A conversation counts as started when the student sends its first message, however long another of their
    /// turns keeps the gate. A hosted competition counts a conversation by when it started, so one opened just before
    /// the clock runs out still counts while the examiner finishes answering another problem.
    /// </summary>
    [Fact]
    public Task Start_stamps_the_conversation_before_waiting_on_the_turn_gate() => RunTestAsync(async service =>
    {
        // Another of the user's turns under way, holding their gate
        var otherTurn = await _gate.AcquireAsync(_ownerId, CancellationToken.None);

        // Open a conversation, which has to wait for that turn
        var starting = service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // A moment before the gate lets it through
        var waitingAt = DateTimeOffset.UtcNow;

        // The other turn finishes, letting it through
        otherTurn.Dispose();

        // The conversation, once it got through
        var started = await starting;

        // When it is stored as having started
        var startedAt = await QueryValueAsync(context => context.DefenseSessions
            .Where(session => session.Id == started.Id)
            .Select(session => session.CreatedAt)
            .SingleAsync());

        // The stored start is from before the gate let it through
        Assert.True(startedAt <= waitingAt);
    });

    /// <summary>
    /// A student's message is stamped when they send it, however long another of their turns keeps the gate. A hosted
    /// competition counts what they wrote by when they wrote it, so a message sent just before the clock runs out
    /// still counts while the examiner finishes answering another problem.
    /// </summary>
    [Fact]
    public Task Continue_stamps_the_message_before_waiting_on_the_turn_gate() => RunTestAsync(async service =>
    {
        // A conversation to carry on
        var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

        // Another of the user's turns under way, holding their gate
        var otherTurn = await _gate.AcquireAsync(_ownerId, CancellationToken.None);

        // A moment just before the message is sent
        var beforeSending = DateTimeOffset.UtcNow;

        // Send the next message, which has to wait for that turn
        var continuing = service.ContinueAsync(
            _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN);

        // A moment before the gate lets it through
        var waitingAt = DateTimeOffset.UtcNow;

        // The other turn finishes, letting it through
        otherTurn.Dispose();

        // The conversation, once the message got through
        var continued = await continuing;

        // The message carries the moment it was sent: not the earlier stamp of the reply above it, and not the later
        // moment the gate let it through
        Assert.InRange(continued.Turns[3].CreatedAt, beforeSending, waitingAt);
    });

    /// <summary>
    /// Two messages sent into one conversation at once, as from two tabs, leave its stamps rising turn by turn. Both
    /// are sent before either is answered, so the one let through second goes in below a reply that landed after it
    /// was sent. Anything that reads the stamps as the order of the turns would otherwise see that conversation step
    /// back.
    /// </summary>
    [Fact]
    public Task Messages_sent_into_one_conversation_at_once_keep_its_stamps_in_order() => RunTestAsync(
        async service =>
        {
            // A conversation to send into
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

            // Another of the user's turns under way, holding their gate, so both messages are sent before either is
            // answered
            var otherTurn = await _gate.AcquireAsync(_ownerId, CancellationToken.None);

            // Send from both tabs
            var sending = Task.WhenAll(
                service.ContinueAsync(_ownerId, started.Id, new ContinueDefenseRequest("from one tab"), Language.EN),
                service.ContinueAsync(_ownerId, started.Id, new ContinueDefenseRequest("from the other"), Language.EN));

            // The other turn finishes, letting them through one after the other
            otherTurn.Dispose();

            // Wait for both to be answered
            await sending;

            // The conversation's stamps as stored, in turn order
            var stamps = Assert.Single(await service.ListAsync(
                    _ownerId, new HandoutEnvironmentTarget("handout-1", "prob-1")))
                .Turns.Select(turn => turn.CreatedAt)
                .ToList();

            // The stamps never step back from one turn to the next
            Assert.Equal(stamps.Order(), stamps);
        },
        // A message cap with room for both tabs' messages after the first one
        services => services.Configure<DefenseLimits>(limits => limits.MaxMessagesPerDefense = 3));

    /// <summary>
    /// A turn aborted after its calls have cost us still records the accrued spend — on its own row, with no session
    /// left behind — so the cost isn't lost to the cancel.
    /// </summary>
    [Fact]
    public Task Cancelled_turn_records_the_accrued_spend()
    {
        // An examiner that runs up cost, then the client aborts before it can finish.
        _examiner = CancellingAfterCost();

        // Start the turn and assert the abort still recorded it.
        return RunTestAsync(async service =>
        {
            // A token the examiner cancels mid-turn, as a client abort would.
            _abort = new CancellationTokenSource();

            // Starting runs the examiner, which runs up cost and then aborts.
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => service.StartAsync(_ownerId, Request("prob-1", "my defense"), _abort.Token));

            // The abort still recorded the turn, and left no half-built conversation.
            await QueryAsync(async context =>
            {
                // The user's single spend row for the cancelled turn.
                var spend = Assert.Single(
                    await context.DefenseSpends.Where(row => row.UserId == _ownerId).ToListAsync());

                // It carries what the turn cost before it aborted, with no revision count to record.
                Assert.Equal(_cancelUsage.Cost, spend.Cost);
                Assert.Equal(_cancelUsage.PromptTokens, spend.PromptTokens);
                Assert.Equal(_cancelUsage.CompletionTokens, spend.CompletionTokens);
                Assert.Equal(0, spend.Revisions);

                // The aborted start persisted no session or turns.
                Assert.Equal(0, await context.DefenseSessions.CountAsync());
                Assert.Equal(0, await context.DefenseTurns.CountAsync());
            });
        });
    }

    /// <summary>
    /// A turn aborted before any call ran records nothing — the accrued-nothing guard keeps a junk row out.
    /// </summary>
    [Fact]
    public Task Cancel_before_any_call_bills_records_nothing()
    {
        // An examiner that aborts having run up nothing.
        _examiner = new CancellingExaminer(
            ModelUsage.Zero, () => new OperationCanceledException(), () => _abort?.Cancel());

        // Start the turn and assert no spend row lands.
        return RunTestAsync(async service =>
        {
            // A token the examiner cancels mid-turn, as a client abort would.
            _abort = new CancellationTokenSource();

            // Starting aborts before running any call.
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => service.StartAsync(_ownerId, Request("prob-1", "my defense"), _abort.Token));

            // No call ran, so nothing was recorded.
            Assert.Equal(0, await QueryValueAsync(context =>
                context.DefenseSpends.CountAsync(row => row.UserId == _ownerId)));
        });
    }

    /// <summary>
    /// Repeatedly cancelling turns accumulates their cost until the daily ceiling is reached, at which point the next
    /// turn is refused — so a user can't dodge the ceiling by aborting every turn.
    /// </summary>
    [Fact]
    public Task Repeated_cancels_accumulate_until_the_ceiling_refuses()
    {
        // An examiner that runs up cost, then aborts, on every turn.
        _examiner = CancellingAfterCost();

        // Cancel repeatedly and assert the accrued spend eventually trips the ceiling.
        return RunTestAsync(async service =>
        {
            // Cancel enough turns to push the accrued spend over the ceiling; at 0.40 a turn, three reach 1.20.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                // A fresh token each turn, cancelled mid-turn by the examiner.
                _abort = new CancellationTokenSource();

                // Starting runs the examiner, which runs up cost and then aborts.
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => service.StartAsync(_ownerId, Request("prob-1", "my defense"), _abort.Token));
            }

            // Each cancelled turn recorded its spend.
            Assert.Equal(3, await QueryValueAsync(context =>
                context.DefenseSpends.CountAsync(row => row.UserId == _ownerId)));

            // With the accrued cancels over the ceiling, the next turn is refused before the examiner runs.
            await Assert.ThrowsAsync<DefenseSpendLimitException>(
                () => service.StartAsync(_ownerId, Request("prob-1", "one more")));
        });
    }

    /// <summary>
    /// An OperationCanceledException whose request token never fired, the shape an upstream HTTP/LLM timeout
    /// takes,
    /// isn't recorded: it's our fault, not the user's, even though its calls cost us.
    /// </summary>
    [Fact]
    public Task An_upstream_timeout_is_not_charged()
    {
        // The turn runs up cost, then throws a cancellation without the request token ever being cancelled.
        _examiner = new CancellingExaminer(_cancelUsage, () => new OperationCanceledException());

        // Start with an uncancelled token and assert nothing is recorded.
        return RunTestAsync(async service =>
        {
            // The start surfaces the cancellation unchanged.
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => service.StartAsync(_ownerId, Request("prob-1", "my defense")));

            // The token never fired, so it wasn't a client abort: nothing counts against the user's ceiling.
            Assert.Equal(0, await QueryValueAsync(context =>
                context.DefenseSpends.CountAsync(row => row.UserId == _ownerId)));
        });
    }

    /// <summary>
    /// A turn that fails for a reason other than a cancellation isn't recorded: the failure is our fault, not the
    /// user's, so it stays off their ceiling even though its calls cost us.
    /// </summary>
    [Fact]
    public Task A_non_cancellation_failure_is_not_charged()
    {
        // The turn runs up cost, then fails the way an exhausted-retry model error would.
        _examiner = new CancellingExaminer(_cancelUsage, () => new InvalidOperationException("model unavailable"));

        // Start the turn and assert nothing is recorded.
        return RunTestAsync(async service =>
        {
            // The start surfaces the failure unchanged.
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.StartAsync(_ownerId, Request("prob-1", "my defense")));

            // No spend row: our fault doesn't count against the user's ceiling.
            Assert.Equal(0, await QueryValueAsync(context =>
                context.DefenseSpends.CountAsync(row => row.UserId == _ownerId)));
        });
    }

    /// <summary>
    /// A start the client aborts just as the examiner answers still saves the conversation, what it defends, and the
    /// turn's spend row.
    /// </summary>
    [Fact]
    public Task Start_aborted_as_the_examiner_answers_still_saves_the_turn()
    {
        // The suite's own examiner, with the client aborting the moment its answer is in.
        _examiner = new AbortingAfterReplyExaminer(_examiner, () => _abort?.Cancel());

        // Start the turn and assert everything it wrote landed.
        return RunTestAsync(async service =>
        {
            // A token the examiner cancels as it answers, as a client closing the tab would.
            _abort = new CancellationTokenSource();

            // Starting runs the examiner, which answers and then sees the abort.
            await service.StartAsync(_ownerId, Request("prob-1", "my defense"), _abort.Token);

            // The token fired before the writes, so they ran past a real abort.
            Assert.True(_abort.IsCancellationRequested);

            // The conversation, its target, and its spend row were all written.
            await QueryAsync(async context =>
            {
                // The opener, the student's message, and the examiner's reply.
                Assert.Equal(3, await context.DefenseTurns.CountAsync());

                // The row saying what the session defends.
                Assert.Equal(1, await context.HandoutEnvironmentDefenses.CountAsync());

                // The turn's one spend row, at what the examiner charged.
                var spend = Assert.Single(
                    await context.DefenseSpends.Where(row => row.UserId == _ownerId).ToListAsync());
                Assert.Equal(TurnCost, spend.Cost);
            });
        });
    }

    /// <summary>
    /// A continue the client aborts just as the examiner answers still saves the student's message, the reply, and
    /// the turn's spend row.
    /// </summary>
    [Fact]
    public Task Continue_aborted_as_the_examiner_answers_still_saves_the_turn()
    {
        // The suite's own examiner, with the client aborting the moment its answer is in.
        _examiner = new AbortingAfterReplyExaminer(_examiner, () => _abort?.Cancel());

        // Start a session, continue it, and assert the continued turn landed.
        return RunTestAsync(async service =>
        {
            // Open a session while there is no token for the examiner to cancel.
            var started = await service.StartAsync(_ownerId, Request("prob-1", "my defense"));

            // A token the examiner cancels as it answers the next message.
            _abort = new CancellationTokenSource();

            // Continuing runs the examiner, which answers and then sees the abort.
            await service.ContinueAsync(
                _ownerId, started.Id, new ContinueDefenseRequest("my next point"), Language.EN, _abort.Token);

            // The token fired before the write, so it ran past a real abort.
            Assert.True(_abort.IsCancellationRequested);

            // Both new turns and their spend row were written.
            await QueryAsync(async context =>
            {
                // The start's three turns, then the student's message and the reply to it.
                Assert.Equal(5, await context.DefenseTurns.CountAsync());

                // One spend row for the start and one for the continue.
                Assert.Equal(2, await context.DefenseSpends.CountAsync(row => row.UserId == _ownerId));
            });
        });
    }

    /// <summary>
    /// An examiner that runs up the standard cancel cost, cancels the request mid-turn, then throws the
    /// cancellation — the shape a client abort takes once its calls have run.
    /// </summary>
    /// <returns>The cancelling examiner.</returns>
    private CancellingExaminer CancellingAfterCost() =>
        new(_cancelUsage, () => new OperationCanceledException(), () => _abort?.Cancel());

    /// <summary>
    /// Starts a session, reporting whether it cleared the spend ceiling (true) or was refused by it (false); any other
    /// failure propagates.
    /// </summary>
    /// <param name="service">The service under test.</param>
    /// <param name="content">The student's first message.</param>
    /// <returns>True when the start succeeded, false when the spend ceiling refused it.</returns>
    private static async Task<bool> AttemptStartAsync(IDefenseSessionService service, string content)
    {
        // A start clears the ceiling unless it throws the spend-limit refusal
        try
        {
            // Attempt the start
            await service.StartAsync(_ownerId, Request("prob-1", content));

            // It got through
            return true;
        }
        catch (DefenseSpendLimitException)
        {
            // The ceiling refused it
            return false;
        }
    }

    /// <summary>
    /// Builds a session start for an environment and student message. Every call shares one throwaway handout
    /// unless <paramref name="handoutContentId"/> is overridden, so <paramref name="environmentId"/> alone is
    /// enough to tell targets apart across most of these tests.
    /// </summary>
    /// <param name="environmentId">The environment's id within its handout.</param>
    /// <param name="content">The student's first message.</param>
    /// <param name="photoIds">The photos the message carries, in page order.</param>
    /// <param name="handoutContentId">The handout the environment belongs to.</param>
    /// <returns>The session start.</returns>
    private static DefenseSessionStart Request(
        string environmentId, string content, IReadOnlyList<Guid>? photoIds = null,
        string handoutContentId = "handout-1") =>
        new(new StartDefenseRequest(new HandoutEnvironmentTarget(handoutContentId, environmentId), content, photoIds),
            Language.EN);

    /// <summary>
    /// The links a turn hands out to the photos it went out with: each page's, followed by each of its drawings'.
    /// </summary>
    /// <param name="turn">The turn as an answer carries it.</param>
    /// <returns>Each photo's and drawing's id beside its link, in the order the turn carries them.</returns>
    private static IReadOnlyList<(Guid, string)> LinksOf(DefenseTurnDto turn) =>
        [.. turn.Photos.SelectMany(photo => photo.Crops
            .Select(crop => (crop.Id, crop.Link))
            .Prepend((photo.Id, photo.Link)))];

    /// <summary>
    /// The links a stored photo is shown by: its page's, followed by each listed drawing's, each reaching the file the
    /// photo's reading stored.
    /// </summary>
    /// <param name="photoId">The photo.</param>
    /// <param name="cropIds">The photo's drawings, in the order they should come.</param>
    /// <returns>The photo's id and each drawing's, each beside its link.</returns>
    private static IReadOnlyList<(Guid, string)> Linked(Guid photoId, params Guid[] cropIds) =>
    [
        (photoId, $"read:defense/photos/{photoId}.jpg"),
        .. cropIds.Select(cropId => (cropId, $"read:defense/photos/{photoId}/crops/{cropId}.jpg")),
    ];

    /// <summary>
    /// Builds a session start against one of the seeded competition problems.
    /// </summary>
    /// <param name="problemId">The problem being argued.</param>
    /// <param name="content">The student's first message.</param>
    /// <returns>The session start.</returns>
    private static DefenseSessionStart ProblemRequest(Guid problemId, string content) =>
        new(new StartDefenseRequest(new ProblemTarget(problemId), content), Language.EN);

    /// <summary>
    /// Puts one user's spend for the day exactly on the configured ceiling, attached to no conversation.
    /// </summary>
    /// <param name="userId">Whose spend to seed; the owner's by default.</param>
    /// <returns>A task that completes once the row is written.</returns>
    private Task SeedSpendAtCeilingAsync(Guid? userId = null) => QueryAsync(async context =>
    {
        // A spend row that meets the ceiling
        context.DefenseSpends.Add(DefenseSeed.NewSpend(
            userId ?? _ownerId, 1.00m, countsAgainstCeiling: true, DateTimeOffset.UtcNow));

        // Commit the seeded spend
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Makes the owner a reviewer of the proposals, which takes their address on the MathComps organization's list.
    /// </summary>
    /// <returns>A task that completes once the address is on the MathComps organization's list.</returns>
    private Task MakeOwnerReviewerAsync() => QueryAsync(async context =>
    {
        // The owner's account
        var owner = await context.Users.SingleAsync(user => user.Id == _ownerId);

        // The owner's account given an address
        owner.Email = "owner@example.com";

        // The owner's address on the MathComps organization's list
        SelectionSeed.NewMember(context, "owner@example.com", DateTimeOffset.UtcNow);

        // Commit the membership
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Deletes the proposal filing the problem parked among the proposals, as the selection deletes one.
    /// </summary>
    /// <returns>A task that completes once the deletion is committed.</returns>
    private Task DeleteTheProposalAsync() => QueryAsync(async context =>
    {
        // The proposal filing the problem
        var proposal = await context.Proposals.SingleAsync(candidate => candidate.ProblemId == _proposedProblemId);

        // Deleted, as the selection deletes one
        proposal.DeletedAt = DateTimeOffset.UtcNow;

        // Commit the deletion
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Moves the start of the owner's clock on the graded round to a given instant.
    /// </summary>
    /// <param name="startedAt">When the clock starts.</param>
    /// <returns>A task that completes once the entry is written.</returns>
    private Task StartOwnersClockAtAsync(DateTimeOffset startedAt) => QueryAsync(async context =>
    {
        // The owner's entry
        var entry = await context.HostedEntries.SingleAsync(
            candidate => candidate.UserId == _ownerId && candidate.RoundId == _roundId);

        // Its clock started then
        entry.StartedAt = startedAt;

        // Commit the start
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Hands the owner's entry into the graded round in, now.
    /// </summary>
    /// <returns>A task that completes once the hand-in is written.</returns>
    private Task HandInOwnersEntryAsync() => QueryAsync(async context =>
    {
        // The owner's entry
        var entry = await context.HostedEntries.SingleAsync(
            candidate => candidate.UserId == _ownerId && candidate.RoundId == _roundId);

        // Closed now
        entry.FinishedAt = DateTimeOffset.UtcNow;

        // Commit the hand-in
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Moves the proposed problem into a paper of a fresh graded group, the way finalizing a board moves a proposal
    /// into a competition's round. The proposal filing it stays.
    /// </summary>
    /// <param name="opensAt">When the paper's group opens.</param>
    /// <returns>A task that completes once the move is committed.</returns>
    private Task MoveProposalIntoPaperAsync(DateTimeOffset opensAt) => QueryAsync(async context =>
    {
        // The group the paper runs in, closing a month after it opens
        var group = new HostedGroup
        {
            Id = Guid.CreateVersion7(),
            Slug = "mc-paper",
            OpensAt = opensAt,
            ClosesAt = opensAt.AddMonths(1),
            ClockMinutes = 180,
            AllowsReentry = false,
            ProblemCount = 1,
        };
        context.HostedGroups.Add(group);

        // The paper's round, embargoed until the group closes
        var round = new Round
        {
            Id = Guid.CreateVersion7(),
            CompetitionId = CompetitionTreeSeed.Chain(context, "mathcomps-advanced-october").Id,
            SeasonId = (await context.Seasons.SingleAsync()).Id,
            Date = new DateOnly(2026, 11, 1),
            VisibleSince = group.ClosesAt,
            HostedGroupId = group.Id,
        };
        context.Rounds.Add(round);

        // The proposed problem
        var problem = await context.Problems.SingleAsync(candidate => candidate.Id == _proposedProblemId);

        // Taken into the paper's round
        problem.RoundId = round.Id;

        // Commit the move
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Builds a report against one of a conversation's replies, as the feedback service would write it.
    /// </summary>
    /// <param name="sessionId">The conversation the reported reply was given in.</param>
    /// <param name="turnId">The reported reply.</param>
    /// <param name="category">The way the reply went wrong.</param>
    /// <param name="comment">The student's own account of it, or null when they gave none.</param>
    /// <returns>The report, ready to add.</returns>
    /// <remarks>
    /// Built here rather than through the feedback service, which this suite doesn't register.
    /// </remarks>
    private static DefenseTurnReport NewReport(
        Guid sessionId, Guid turnId, DefenseReportCategory category, string? comment) => new()
        {
            SessionId = sessionId,
            TurnId = turnId,
            Categories = [category],
            Comment = comment,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

    /// <summary>
    /// Builds a student's answer for a whole conversation, as the feedback service would write it.
    /// </summary>
    /// <param name="sessionId">The conversation being answered for.</param>
    /// <param name="outcome">What the examiner did for them.</param>
    /// <returns>The answer, ready to add.</returns>
    /// <inheritdoc cref="NewReport" path="/remarks"/>
    private static DefenseSessionFeedback NewFeedback(Guid sessionId, DefenseOutcome outcome) => new()
    {
        SessionId = sessionId,
        Outcome = outcome,
        Comment = null,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    /// <summary>
    /// A test double for <see cref="IDefenseContentResolver{TTarget}"/> standing in for the site's own content: every
    /// target resolves to the same fixed problem, except the environments a test withholds.
    /// </summary>
    private sealed class FakeDefenseContentResolver : IDefenseContentResolver<DefenseTarget>
    {
        /// <summary>
        /// The statement every resolved problem carries.
        /// </summary>
        public const string Statement = "the statement";

        /// <summary>
        /// The reference every resolved problem carries.
        /// </summary>
        private const string Reference = "the reference";

        /// <summary>
        /// Environment ids that resolve to nothing, standing in for a target the site has no content for.
        /// </summary>
        public HashSet<string> UnknownEnvironmentIds { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// The statements every target has now by language, which a test changes to stand in for an edit.
        /// </summary>
        public IReadOnlyDictionary<Language, string> CurrentStatements { get; set; } =
            new Dictionary<Language, string> { [Language.SK] = Statement };

        /// <summary>
        /// Whether reading the statements fails, standing in for a source that cannot be reached.
        /// </summary>
        public bool StatementsFail { get; set; }

        /// <inheritdoc/>
        public Task<DefenseProblemContent?> ResolveAsync(
            DefenseTarget target, Language language, CancellationToken cancellationToken)
        {
            // A withheld handout environment resolves to nothing, as an unpublished or deleted one would
            if (target is HandoutEnvironmentTarget handout
                && UnknownEnvironmentIds.Contains(handout.EnvironmentId))
                return Task.FromResult<DefenseProblemContent?>(null);

            // Otherwise the same fixed problem, whatever was asked for
            return Task.FromResult<DefenseProblemContent?>(
                new DefenseProblemContent(Statement, Reference, [], GradingNote: null));
        }

        /// <inheritdoc/>
        public Task<IReadOnlyDictionary<Language, string>> ResolveStatementsAsync(
            DefenseTarget target, CancellationToken cancellationToken) =>
            // The same statements whatever was asked for, unless the source cannot be reached
            StatementsFail
                ? Task.FromException<IReadOnlyDictionary<Language, string>>(
                    new HttpRequestException("the source cannot be reached"))
                : Task.FromResult(CurrentStatements);
    }

    /// <summary>
    /// An examiner whose turn keeps leaking until the revision cap runs out and the constrained fallback ships, so a
    /// test has a real run to read back rather than the single clean attempt the plain fake produces.
    /// </summary>
    private sealed class DraftingExaminer : IExaminer
    {
        /// <inheritdoc/>
        public Task<ExaminerTurnOutcome> NextReplyAsync(
            ExaminerInput input, ModelUsageAccumulator turnUsage, CancellationToken cancellationToken)
        {
            // The turn's cost, folded the way the real engine folds each call as it lands.
            turnUsage.Add(new ModelUsage(
                DraftCallCost * 3, PromptTokens: 30, CompletionTokens: 6, ReasoningTokens: 0,
                CachedPromptTokens: 0));

            // The first draft, sent back for handing over the counterexample on its way out of a complete solution.
            var rejected = new ExaminerAttempt(
                "a leaky draft.",
                RevisionNote: "",
                new MathCheckResult(Holds: true, Correction: "", Closes: true, Owed: "", Complete: true),
                new LeakCheckResult(Leaks: true, WhatLeaked: "the counterexample"),
                new LanguageCheckResult(false, "English", false),
                new RouteCheckResult("", "", "", false),
                [_draftCall],
                _draftDurationsMs[0]);

            // The second, written under the note that leak produced, giving the same thing away again and asking on
            // although the math-check finds the solution complete.
            var revised = rejected with
            {
                Reply = "another leaky draft.",
                RevisionNote = DraftRevisionNote,
                MathCheck = rejected.MathCheck with { Closes = false },
                DurationMs = _draftDurationsMs[1],
            };

            // The fallback the exhausted cap retreats to, which is what ships.
            var fallback = new ExaminerAttempt(
                "so what makes that step work?",
                DraftHoldNote,
                new MathCheckResult(
                    Holds: true, Correction: "", Closes: false, Owed: "the whole argument", Complete: false),
                new LeakCheckResult(Leaks: false, WhatLeaked: ""),
                new LanguageCheckResult(false, "English", false),
                new RouteCheckResult("", "", "", false),
                [_draftCall],
                _draftDurationsMs[2]);

            // The turn, ending on the fallback rather than on a draft that came back clean.
            return Task.FromResult(new ExaminerTurnOutcome(
                [rejected, revised, fallback], SafeFallback: true, turnUsage.Accrued));
        }

        /// <inheritdoc/>
        public Task<ExaminerAttempt> CheckReplyAsync(
            ExaminerInput input, string reply, ModelUsageAccumulator checkUsage, CancellationToken cancellationToken) =>
            // The session service only ever asks for a turn, so judging a lone reply is never reached
            throw new NotSupportedException();
    }

    /// <summary>
    /// An examiner that runs up cost and then fails, standing in for a turn that dies mid-flight.
    /// </summary>
    /// <param name="usage">The cost to run up before failing.</param>
    /// <param name="failure">Builds the exception thrown after the cost is run up, fresh for each call.</param>
    /// <param name="abort">Cancels the request token before throwing, to model a client abort; null for a fault that
    /// isn't a cancellation of the caller's token.</param>
    private sealed class CancellingExaminer(ModelUsage usage, Func<Exception> failure, Action? abort = null) : IExaminer
    {
        /// <inheritdoc/>
        public Task<ExaminerTurnOutcome> NextReplyAsync(
            ExaminerInput input, ModelUsageAccumulator turnUsage, CancellationToken cancellationToken)
        {
            // Run up the turn's cost the way the real engine folds each call as it lands.
            turnUsage.Add(usage);

            // Cancel the request mid-turn when the test wants a client abort, so the service sees its own token fire.
            abort?.Invoke();

            // Then fail before returning a reply, as a cancelled or erroring turn would.
            throw failure();
        }

        /// <inheritdoc/>
        public Task<ExaminerAttempt> CheckReplyAsync(
            ExaminerInput input, string reply, ModelUsageAccumulator checkUsage, CancellationToken cancellationToken) =>
            // The session service only ever asks for a turn, so judging a lone reply is never reached
            throw new NotSupportedException();
    }

    /// <summary>
    /// An examiner that answers in full and then sees the client abort before the answer is handed back, standing in
    /// for a tab closed between the examiner's answer and the turn's save.
    /// </summary>
    /// <param name="inner">The examiner whose answer is handed back.</param>
    /// <param name="abort">Cancels the request token once the answer is in.</param>
    private sealed class AbortingAfterReplyExaminer(IExaminer inner, Action abort) : IExaminer
    {
        /// <inheritdoc/>
        public async Task<ExaminerTurnOutcome> NextReplyAsync(
            ExaminerInput input, ModelUsageAccumulator turnUsage, CancellationToken cancellationToken)
        {
            // The full answer, its cost included.
            var outcome = await inner.NextReplyAsync(input, turnUsage, cancellationToken);

            // The client aborts the moment the answer is in.
            abort();

            // The answer goes back all the same, as it does from an engine whose last call has finished.
            return outcome;
        }

        /// <inheritdoc/>
        public Task<ExaminerAttempt> CheckReplyAsync(
            ExaminerInput input, string reply, ModelUsageAccumulator checkUsage, CancellationToken cancellationToken) =>
            // The session service only ever asks for a turn, so judging a lone reply is never reached
            throw new NotSupportedException();
    }

    /// <summary>
    /// An examiner whose reply closes the examination while <see cref="Closes"/> is set and asks on otherwise.
    /// </summary>
    private sealed class ClosingExaminer : IExaminer
    {
        /// <summary>
        /// Whether the next reply closes the examination.
        /// </summary>
        public bool Closes { get; set; }

        /// <inheritdoc/>
        public Task<ExaminerTurnOutcome> NextReplyAsync(
            ExaminerInput input, ModelUsageAccumulator turnUsage, CancellationToken cancellationToken)
        {
            // The one reply the turn sends, cleared by every guard, closing the examination when told to.
            var attempt = new ExaminerAttempt(
                Closes ? "Nothing more from me." : "So why does that step hold?",
                RevisionNote: "",
                new MathCheckResult(
                    Holds: true, Correction: "", Closes: Closes, Owed: "", Complete: Closes),
                new LeakCheckResult(Leaks: false, WhatLeaked: ""),
                new LanguageCheckResult(false, "English", false),
                new RouteCheckResult("", "", "", false),
                Calls: [],
                DurationMs: 0);

            // The turn, with that attempt alone.
            return Task.FromResult(new ExaminerTurnOutcome([attempt], SafeFallback: false, turnUsage.Accrued));
        }

        /// <inheritdoc/>
        public Task<ExaminerAttempt> CheckReplyAsync(
            ExaminerInput input, string reply, ModelUsageAccumulator checkUsage, CancellationToken cancellationToken) =>
            // The session service only ever asks for a turn, so judging a lone reply is never reached
            throw new NotSupportedException();
    }

    /// <summary>
    /// An examiner that hands every turn to another, keeping the input each turn was run over.
    /// </summary>
    /// <param name="inner">The examiner that answers.</param>
    private sealed class RecordingExaminer(IExaminer inner) : IExaminer
    {
        /// <summary>
        /// The input of every turn run, in order.
        /// </summary>
        public List<ExaminerInput> Inputs { get; } = [];

        /// <inheritdoc/>
        public Task<ExaminerTurnOutcome> NextReplyAsync(
            ExaminerInput input, ModelUsageAccumulator turnUsage, CancellationToken cancellationToken)
        {
            // Keep what the turn was run over.
            Inputs.Add(input);

            // The other examiner's answer.
            return inner.NextReplyAsync(input, turnUsage, cancellationToken);
        }

        /// <inheritdoc/>
        public Task<ExaminerAttempt> CheckReplyAsync(
            ExaminerInput input, string reply, ModelUsageAccumulator checkUsage, CancellationToken cancellationToken) =>
            // The session service only ever asks for a turn, so judging a lone reply is never reached
            throw new NotSupportedException();
    }
}

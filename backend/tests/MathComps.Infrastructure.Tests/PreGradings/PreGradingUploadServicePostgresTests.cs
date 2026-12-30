using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;

namespace MathComps.Infrastructure.Tests.PreGradings;

/// <summary>
/// Integration tests for <see cref="PreGradingUploadService"/> against a real PostgreSQL database: what a results
/// file lands as, what it leaves as it was, and what keeps it out.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class PreGradingUploadServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IPreGradingUploadService>(fixture)
{
    /// <summary>
    /// What addresses the graded group.
    /// </summary>
    private const string GroupSlug = "mc-graded";

    /// <summary>
    /// The slug of the problem the results are about.
    /// </summary>
    private const string Problem = "mathcomps-elementary-september-1";

    /// <summary>
    /// The slug of the round's second problem.
    /// </summary>
    private const string SecondProblem = "mathcomps-elementary-september-2";

    /// <summary>
    /// A commit's full hash.
    /// </summary>
    private const string FirstCommit = "1111111111111111111111111111111111111111";

    /// <summary>
    /// Another commit's full hash.
    /// </summary>
    private const string SecondCommit = "2222222222222222222222222222222222222222";

    /// <summary>
    /// When every clock started.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When the grading finished, in a zone ahead of UTC.
    /// </summary>
    private static readonly DateTimeOffset _finishedAt = new(2026, 9, 21, 2, 10, 0, TimeSpan.FromHours(1));

    /// <summary>
    /// When the next day's grading finished.
    /// </summary>
    private static readonly DateTimeOffset _laterFinishedAt = _finishedAt.AddDays(1);

    /// <summary>
    /// Alice's message from before her clock, which counts for nothing.
    /// </summary>
    private static readonly MessageReference _beforeHerClock = new(Conversation: 1, Message: 0);

    /// <summary>
    /// Alice's opening message in her first counting conversation.
    /// </summary>
    private static readonly MessageReference _aliceOpening = new(Conversation: 2, Message: 0);

    /// <summary>
    /// The examiner's reply to it.
    /// </summary>
    private static readonly MessageReference _examinerReply = new(Conversation: 2, Message: 1);

    /// <summary>
    /// Alice's answer to the reply.
    /// </summary>
    private static readonly MessageReference _aliceAnswer = new(Conversation: 2, Message: 2);

    /// <summary>
    /// Alice's opening message in her second counting conversation.
    /// </summary>
    private static readonly MessageReference _aliceLaterOpening = new(Conversation: 3, Message: 0);

    /// <summary>
    /// Bob's only message about the problem.
    /// </summary>
    private static readonly MessageReference _bobOpening = new(Conversation: 1, Message: 0);

    /// <summary>
    /// A number no message has.
    /// </summary>
    private static readonly MessageReference _nowhere = new(Conversation: 2, Message: 9);

    /// <summary>
    /// The problem the results are about.
    /// </summary>
    private readonly Guid _problemId = Guid.CreateVersion7();

    /// <summary>
    /// The round's second problem.
    /// </summary>
    private readonly Guid _secondProblemId = Guid.CreateVersion7();

    /// <summary>
    /// The entry of a student with two counting conversations.
    /// </summary>
    private readonly Guid _aliceEntryId = Guid.CreateVersion7();

    /// <summary>
    /// The entry of a student with one.
    /// </summary>
    private readonly Guid _bobEntryId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's first counting conversation, her second about the problem.
    /// </summary>
    private readonly Guid _aliceSessionId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's second counting conversation, her third about the problem.
    /// </summary>
    private readonly Guid _aliceLaterSessionId = Guid.CreateVersion7();

    /// <summary>
    /// A grader of the round.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// What says which texts don't render, everything rendering unless a test says otherwise.
    /// </summary>
    private readonly FakePreGradingRenderCheck _renderCheck = new();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The service under test with what it reads through
        services.AddPreGradingUpload();

        // With the render check the test steers
        services.AddSingleton<IPreGradingRenderCheck>(_renderCheck);
    }

    /// <summary>
    /// Each proposal lands on its rows, the full mark taken, with each message number on the turn the grading dialog
    /// numbers that way.
    /// </summary>
    [Fact]
    public Task A_write_lands_each_message_number_on_its_turn() => RunTestAsync(async service =>
    {
        // Both students' proposals, written
        var outcome = await UploadAsync(
            service, NewResults(FirstCommit, AliceProposal(), BobProposal()), dryRun: false);

        // The report sums what each proposal suggests
        var accepted = Assert.IsType<AcceptedUpload>(outcome);
        Assert.Empty(accepted.Kept);
        Assert.Equal(2, accepted.SolutionCount);
        Assert.Equal(
            [
                new UploadedProposal(_aliceEntryId, "Alice", Mark: 6, Help: 1, "could be 4", RemarkCount: 1),
                new UploadedProposal(_bobEntryId, "Bob", Mark: 0, Help: 0, NeedsDecision: null, RemarkCount: 0),
            ],
            accepted.Proposals);

        await QueryAsync(async context =>
        {
            // The run keeps the instant it finished
            Assert.Equal(_finishedAt, (await context.PreGradings.SingleAsync()).FinishedAt);

            // Alice's lines in order, each with the turns it rests on
            var lines = await context.GradeProposalPoints
                .Where(point => context.GradeProposals
                    .Any(proposal => proposal.Id == point.ProposalId && proposal.EntryId == _aliceEntryId))
                .OrderBy(point => point.Position)
                .Select(point => new
                {
                    point.Kind,
                    point.Points,
                    Turns = point.Turns
                        .OrderBy(link => link.Turn.Sequence)
                        .Select(link => new { link.Turn.SessionId, link.Turn.Sequence })
                        .ToList(),
                })
                .ToListAsync();

            // Their kinds and worth
            Assert.Equal(
                [
                    (GradeProposalPointKind.TheirWork, 5),
                    (GradeProposalPointKind.Help, 1),
                    (GradeProposalPointKind.Missing, null),
                ],
                lines.Select(line => (line.Kind, line.Points)));

            // A message named twice is linked once
            Assert.Equal(
                [(_aliceSessionId, 0), (_aliceSessionId, 2)],
                lines[0].Turns.Select(turn => (turn.SessionId, turn.Sequence)));

            // The last line reaches the third conversation
            Assert.Equal((_aliceLaterSessionId, 0), (lines[2].Turns[0].SessionId, lines[2].Turns[0].Sequence));

            // The remark sits on the examiner's reply
            var remark = await context.GradeProposalRemarks.Include(one => one.Turn).SingleAsync();
            Assert.Equal(
                (_aliceSessionId, 1, DefenseReportCategory.GaveAway),
                (remark.Turn.SessionId, remark.Turn.Sequence, remark.Category));
        });
    });

    /// <summary>
    /// A dry run reports what the upload would add and keep, and writes none of it.
    /// </summary>
    [Fact]
    public Task A_dry_run_reports_the_upload_and_changes_nothing() => RunTestAsync(async service =>
    {
        // A run of both students
        await UploadAsync(service, NewResults(FirstCommit, AliceProposal(), BobProposal()), dryRun: false);

        // A grader takes Alice's solution
        await ClaimAliceAsync();

        // The next day's run
        var results = NewResults(SecondCommit, AliceProposal(), BobProposal()) with { FinishedAt = _laterFinishedAt };

        // Sent without writing
        var dry = Assert.IsType<AcceptedUpload>(await UploadAsync(service, results, dryRun: true));

        // With the first run as it was
        Assert.Equal(1, await QueryValueAsync(context => context.PreGradings.CountAsync()));
        Assert.Equal(2, await QueryValueAsync(context => context.GradeProposals.CountAsync()));

        // And the real upload saying the very same
        var real = Assert.IsType<AcceptedUpload>(await UploadAsync(service, results, dryRun: false));
        Assert.Equal(dry.Proposals, real.Proposals);
        Assert.Equal(dry.Kept, real.Kept);

        // Bob's added
        Assert.Equal([_bobEntryId], dry.Proposals.Select(proposal => proposal.EntryId));

        // Alice's kept
        Assert.Equal([_aliceEntryId], dry.Kept.Select(proposal => proposal.EntryId));
    });

    /// <summary>
    /// A second run lands beside the first, which stays whole.
    /// </summary>
    [Fact]
    public Task A_second_upload_adds_a_run_beside_the_first() => RunTestAsync(async service =>
    {
        // A first run of both students
        await UploadAsync(service, NewResults(FirstCommit, AliceProposal(), BobProposal()), dryRun: false);

        // The next day's run of one of them
        await UploadAsync(
            service, NewResults(SecondCommit, BobProposal()) with { FinishedAt = _laterFinishedAt }, dryRun: false);

        await QueryAsync(async context =>
        {
            // Both runs
            Assert.Equal(
                [FirstCommit, SecondCommit],
                await context.PreGradings.OrderBy(run => run.FinishedAt).Select(run => run.GitCommit).ToListAsync());

            // With every proposal of each
            Assert.Equal(1, await context.GradeProposals.CountAsync(one => one.EntryId == _aliceEntryId));
            Assert.Equal(2, await context.GradeProposals.CountAsync(one => one.EntryId == _bobEntryId));
        });

        // The standings say which solution has a proposal, the one only the first run graded included
        var standings = await QueryValueAsync<IAdminSolutionService, IReadOnlyList<ProblemStandings>>(
            (_, solutions) => solutions.ReadStandingsAsync(GroupSlug));
        Assert.Equal(
            [("Alice", true), ("Bob", true)],
            standings[0].Solutions.Select(solution => (solution.Student, solution.HasProposal)));
        Assert.Equal(
            [("Bob", false)],
            standings[1].Solutions.Select(solution => (solution.Student, solution.HasProposal)));
    });

    /// <summary>
    /// A solution a grader has claimed or ever marked keeps the proposal it has, and any other takes the new one.
    /// </summary>
    /// <param name="claimed">Whether a grader holds a claim on it.</param>
    /// <param name="marks">The mark of each version of its grade, oldest first.</param>
    /// <param name="kept">Whether the proposal it has stays the only one.</param>
    [Theory]
    [InlineData(false, new object[0], false)]
    [InlineData(true, new object[0], true)]
    [InlineData(false, new object[] { 4 }, true)]
    [InlineData(false, new object?[] { 4, null }, true)]
    [InlineData(false, new object?[] { null }, false)]
    public Task A_touched_solution_keeps_its_proposal(bool claimed, object?[] marks, bool kept) => RunTestAsync(
        async service =>
        {
            // A first run of Alice's
            await UploadAsync(service, NewResults(FirstCommit, AliceProposal()), dryRun: false);

            // A grader's claim on her solution, where the case has one
            if (claimed)
                await ClaimAliceAsync();

            // The versions of its grade
            await GradeAliceAsync([.. marks.Cast<int?>()]);

            // The next day's run of it
            var outcome = await UploadAsync(
                service,
                NewResults(SecondCommit, AliceProposal()) with { FinishedAt = _laterFinishedAt },
                dryRun: false);

            // Reported as kept or as added
            var accepted = Assert.IsType<AcceptedUpload>(outcome);
            Assert.Equal(kept ? 1 : 0, accepted.Kept.Count);
            Assert.Equal(kept ? 0 : 1, accepted.Proposals.Count);

            // With the run in either way, and her proposals as reported
            Assert.Equal(2, await QueryValueAsync(context => context.PreGradings.CountAsync()));
            Assert.Equal(kept ? 1 : 2, await QueryValueAsync(context => context.GradeProposals.CountAsync()));
        });

    /// <summary>
    /// A touched solution with no proposal yet still gets its first.
    /// </summary>
    [Fact]
    public Task A_touched_solution_gets_its_first_proposal() => RunTestAsync(async service =>
    {
        // A first run which leaves Alice out
        await UploadAsync(service, NewResults(FirstCommit, BobProposal()), dryRun: false);

        // A grader takes her solution
        await ClaimAliceAsync();

        // The next day's run reaches her
        var outcome = await UploadAsync(
            service, NewResults(SecondCommit, AliceProposal()) with { FinishedAt = _laterFinishedAt }, dryRun: false);

        // Added
        var accepted = Assert.IsType<AcceptedUpload>(outcome);
        Assert.Equal([_aliceEntryId], accepted.Proposals.Select(proposal => proposal.EntryId));
        Assert.Empty(accepted.Kept);
    });

    /// <summary>
    /// A claim and a proposal count for their own problem only, so one on the entry's other problem keeps nothing.
    /// </summary>
    [Fact]
    public Task Nothing_of_the_other_problem_keeps_a_proposal_out() => RunTestAsync(async service =>
    {
        // Bob's proposal on the first problem
        await UploadAsync(service, NewResults(FirstCommit, BobProposal()), dryRun: false);

        // A grader on his solution to the second
        await QueryAsync(async context =>
        {
            // Their claim on the second problem
            context.HostedGradeClaims.Add(new HostedGradeClaim
            {
                EntryId = _bobEntryId,
                ProblemId = _secondProblemId,
                GraderId = _graderId,
            });

            // Submit it
            await context.SaveChangesAsync();
        });

        // The second problem's first proposal for him is added, the first problem's not counting against it
        var onSecond = await UploadAsync(
            service, NewResults(FirstCommit, BobProposal()) with { Problem = SecondProblem }, dryRun: false);
        Assert.Empty(Assert.IsType<AcceptedUpload>(onSecond).Kept);

        // And the first problem takes a new one, the claim being on the second
        var onFirst = await UploadAsync(
            service,
            NewResults(SecondCommit, BobProposal()) with { FinishedAt = _laterFinishedAt },
            dryRun: false);
        Assert.Empty(Assert.IsType<AcceptedUpload>(onFirst).Kept);
    });

    /// <summary>
    /// A grader who takes a solution while the upload is on its way keeps what they see: the upload waits for the
    /// claim and only then reads which solutions are touched.
    /// </summary>
    [Fact]
    public Task A_claim_made_during_the_upload_keeps_the_proposal() => RunTestAsync(async service =>
    {
        // A first run of Alice's
        await UploadAsync(service, NewResults(FirstCommit, AliceProposal()), dryRun: false);

        await QueryAsync(async context =>
        {
            // A grader in the middle of taking her solution
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Holding her entry the way a claim does
            await context.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM hosted_entries WHERE id = {_aliceEntryId} FOR SHARE");

            // The next day's run sent meanwhile
            var waiting = UploadAsync(
                service,
                NewResults(SecondCommit, AliceProposal()) with { FinishedAt = _laterFinishedAt },
                dryRun: false);

            // Wait until it is queued behind the held entry
            await WaitForLockWaiterAsync();

            // The claim
            context.HostedGradeClaims.Add(new HostedGradeClaim
            {
                EntryId = _aliceEntryId,
                ProblemId = _problemId,
                GraderId = _graderId,
            });
            await context.SaveChangesAsync();

            // Committed, which lets the upload go on
            await transaction.CommitAsync();

            // Seen by the upload, which leaves her proposal alone
            Assert.Single(Assert.IsType<AcceptedUpload>(await waiting).Kept);
        });
    });

    /// <summary>
    /// The same results can't go in twice.
    /// </summary>
    [Fact]
    public Task Results_uploaded_already_are_refused() => RunTestAsync(async service =>
    {
        // A run
        var results = NewResults(FirstCommit, AliceProposal());
        await UploadAsync(service, results, dryRun: false);

        // Sent again
        var outcome = await UploadAsync(service, results, dryRun: false);

        // Refused, naming the run by the instant the database keeps
        Assert.Equal(
            [new AlreadyUploaded(_finishedAt.ToUniversalTime())],
            Assert.IsType<RefusedUpload>(outcome).Refusals);

        // With nothing added
        Assert.Equal(1, await QueryValueAsync(context => context.PreGradings.CountAsync()));
    });

    /// <summary>
    /// Results with anything wrong change nothing, everything wrong is named where it is, and the sound results beside
    /// them still land.
    /// </summary>
    [Fact]
    public Task Refused_results_name_every_fault_and_change_nothing() => RunTestAsync(async service =>
    {
        // What the problem holds before
        await UploadAsync(service, NewResults(FirstCommit, BobProposal()), dryRun: false);

        // An entry that has no solution of the problem
        var strangerId = Guid.CreateVersion7();

        // Alice's proposal, with every kind of fault a proposal can hold
        var faulty = new GradeProposalResult(
            _aliceEntryId,
            Summary: " ",
            TheirWork:
            [
                new GradePointResult(Points: 0, " ", [_aliceOpening]),
                new GradePointResult(Points: 4, "Parity", [_nowhere]),
            ],
            Help: [new GradePointResult(Points: 3, "Mod 4", Messages: [])],
            Missing: [new GradeMissingResult("Why odd", [_beforeHerClock])],
            Remarks:
            [
                new GradeRemarkResult(_aliceOpening, "GaveAway", "On her own line"),
                new GradeRemarkResult(_examinerReply, "Praise", "Well asked"),
                new GradeRemarkResult(_examinerReply, "99", " "),
                new GradeRemarkResult(_nowhere, "GaveAway", "About nothing"),
            ],
            NeedsDecision: "",
            FeedbackIdeas: " ");

        // A file with faults of its own too
        var results = new PreGradingResults(
            Problem, "3fa92c1", _finishedAt, " ",
            [
                new GradeProposalResult(strangerId, "Nobody", TheirWork: [], Help: [], Missing: [], Remarks: []),
                faulty,
                AliceProposal(),
            ]);

        // Beside it one about no problem of the group, one whose commit ends in a newline and a sound one
        var outcomes = await service.UploadAsync(
            GroupSlug,
            [
                results,
                results with { Problem = "no-such-problem" },
                NewResults(FirstCommit + "\n", BobProposal()),
                NewResults(SecondCommit) with { Problem = SecondProblem },
            ],
            dryRun: false);

        // Every fault, each named where it is
        Assert.Equal(
            [
                new CommitNotFullHash("3fa92c1"),
                new BlankText("scheme"),
                new NoSuchSolution(strangerId),
                new BlankText("Alice summary"),
                new BlankText("Alice needsDecision"),
                new BlankText("Alice feedbackIdeas"),
                new BlankText("Alice theirWork[0].text"),
                new PointsBelowOne("Alice theirWork[0]", 0),
                new NoSuchMessage("Alice theirWork[1]", _nowhere),
                new NoMessage("Alice help[0]"),
                new NoSuchMessage("Alice missing[0]", _beforeHerClock),
                new PastTopMark("Alice", 7),
                new RemarkOffReply("Alice remarks[0]", _aliceOpening),
                new PraiseRemark("Alice remarks[1]"),
                new BlankText("Alice remarks[2].text"),
                new UnknownCategory("Alice remarks[2]", "99"),
                new NoSuchMessage("Alice remarks[3]", _nowhere),
                new RepeatedSolution("Alice"),
            ],
            Assert.IsType<RefusedUpload>(outcomes[0]).Refusals);

        // The unknown problem and the commit stand refused on their own
        Assert.Equal([new ProblemNotInGroup()], Assert.IsType<RefusedUpload>(outcomes[1]).Refusals);
        Assert.Equal(
            [new CommitNotFullHash(FirstCommit + "\n")],
            Assert.IsType<RefusedUpload>(outcomes[2]).Refusals);

        // The sound one is taken
        Assert.IsType<AcceptedUpload>(outcomes[3]);

        // Landing beside the run from before, which the refused results left as it was
        var runs = await QueryValueAsync(context => context.PreGradings
            .OrderBy(preGrading => preGrading.GitCommit)
            .Select(preGrading => new { preGrading.ProblemId, preGrading.GitCommit })
            .ToListAsync());
        Assert.Equal(
            [(_problemId, FirstCommit), (_secondProblemId, SecondCommit)],
            runs.Select(run => (run.ProblemId, run.GitCommit)));
    });

    /// <summary>
    /// A text the site cannot draw keeps its problem out, named by its student or, in the scheme, on its own.
    /// </summary>
    [Fact]
    public Task A_text_that_does_not_render_keeps_the_problem_out() => RunTestAsync(async service =>
    {
        // An entry that has no solution of the problem
        var strangerId = Guid.CreateVersion7();

        // Texts at fault in the scheme, in a proposal and under that entry
        _renderCheck.Unrendered =
        [
            new UnrenderedText(EntryId: null, "scheme", "Unbalanced math"),
            new UnrenderedText(_aliceEntryId, "theirWork[0].text", "Unknown command"),
            new UnrenderedText(strangerId, "summary", "Unbalanced math"),
        ];

        // Results which are sound otherwise, uploaded for real
        var outcome = await UploadAsync(service, NewResults(FirstCommit, AliceProposal()), dryRun: false);

        // Each named where it is
        Assert.Equal(
            [
                new TextWontRender("scheme", "Unbalanced math"),
                new TextWontRender("Alice theirWork[0].text", "Unknown command"),
                new TextWontRender($"{strangerId} summary", "Unbalanced math"),
            ],
            Assert.IsType<RefusedUpload>(outcome).Refusals);

        // And nothing written
        Assert.Equal(0, await QueryValueAsync(context => context.PreGradings.CountAsync()));
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The students
        var aliceId = Guid.CreateVersion7();
        var bobId = Guid.CreateVersion7();
        context.Users.AddRange(NewUser(aliceId, "Alice"), NewUser(bobId, "Bob"), NewUser(_graderId, "Grader"));

        // The one season the round sits in
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", sortOrder: 100);

        // The graded group with its one round
        var group = NewGroup(context, GroupSlug, _startedAt.AddDays(-5), _startedAt.AddDays(5));
        var roundId = Guid.CreateVersion7();
        NewRound(context, season, group, roundId, "mathcomps-elementary-september", _problemId, _secondProblemId);

        // Alice handed in an hour into her clock
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _aliceEntryId,
            UserId = aliceId,
            RoundId = roundId,
            StartedAt = _startedAt,
            FinishedAt = _startedAt.AddMinutes(60),
        });

        // A conversation of hers from before her clock started, which takes the number 1
        NewConversation(context, Guid.CreateVersion7(), aliceId, _problemId, _startedAt.AddMinutes(-30));

        // Her first counting one, with a reply and her answer to it
        NewConversation(context, _aliceSessionId, aliceId, _problemId, _startedAt.AddMinutes(10));
        NewTurn(context, _aliceSessionId, sequence: 1, TranscriptRole.Examiner, _startedAt.AddMinutes(11));
        NewTurn(context, _aliceSessionId, sequence: 2, TranscriptRole.Candidate, _startedAt.AddMinutes(20));

        // And another
        NewConversation(context, _aliceLaterSessionId, aliceId, _problemId, _startedAt.AddMinutes(30));

        // Bob spoke once
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _bobEntryId,
            UserId = bobId,
            RoundId = roundId,
            StartedAt = _startedAt,
        });
        NewConversation(context, Guid.CreateVersion7(), bobId, _problemId, _startedAt.AddMinutes(20));

        // And once about the second problem
        NewConversation(context, Guid.CreateVersion7(), bobId, _secondProblemId, _startedAt.AddMinutes(25));

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Builds a proposal of Alice's holding a line of each kind and a remark.
    /// </summary>
    /// <returns>The proposal.</returns>
    private GradeProposalResult AliceProposal() => new(
        _aliceEntryId,
        Summary: "Proves the bound",
        TheirWork:
        [
            new GradePointResult(Points: 5, "Parity", [_aliceOpening, _aliceOpening, _aliceAnswer]),
        ],
        Help: [new GradePointResult(Points: 1, "Mod 4", [_examinerReply])],
        Missing: [new GradeMissingResult("Why odd", [_aliceLaterOpening])],
        Remarks: [new GradeRemarkResult(_examinerReply, "GaveAway", "Gave the direction away")],
        NeedsDecision: "could be 4");

    /// <summary>
    /// Builds a proposal of Bob's holding one missing line.
    /// </summary>
    /// <returns>The proposal.</returns>
    private GradeProposalResult BobProposal() => new(
        _bobEntryId,
        Summary: "Only restates the problem",
        TheirWork: [],
        Help: [],
        Missing: [new GradeMissingResult("Everything", [_bobOpening])],
        Remarks: []);

    /// <summary>
    /// Builds the results of the problem.
    /// </summary>
    /// <param name="gitCommit"><inheritdoc cref="PreGrading.GitCommit" path="/summary"/></param>
    /// <param name="proposals">The proposals they hold.</param>
    /// <returns>The results.</returns>
    private static PreGradingResults NewResults(string gitCommit, params GradeProposalResult[] proposals) =>
        // The problem's results with the proposals given
        new(Problem, gitCommit, _finishedAt, "Parity is worth 4", proposals);

    /// <summary>
    /// Has the grader take Alice's solution.
    /// </summary>
    /// <returns>A task representing the write.</returns>
    private Task ClaimAliceAsync() => QueryAsync(async context =>
    {
        // Their claim on it
        context.HostedGradeClaims.Add(new HostedGradeClaim
        {
            EntryId = _aliceEntryId,
            ProblemId = _problemId,
            GraderId = _graderId,
        });

        // Submit it
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Has the grader write versions of Alice's grade.
    /// </summary>
    /// <param name="marks">The mark of each version, oldest first.</param>
    /// <returns>A task representing the writes.</returns>
    private Task GradeAliceAsync(IReadOnlyList<int?> marks) => QueryAsync(async context =>
    {
        // One version per mark, a minute apart
        context.HostedGrades.AddRange(marks.Select((mark, index) => new HostedGrade
        {
            EntryId = _aliceEntryId,
            ProblemId = _problemId,
            Mark = mark,
            Help = 0,
            InternalComment = "Looked at it.",
            IsFinal = false,
            AuthorId = _graderId,
            CreatedAt = _startedAt.AddDays(1).AddMinutes(index),
        }));

        // Submit them
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Uploads one problem's results.
    /// </summary>
    /// <param name="service">The service under test.</param>
    /// <param name="results">The results.</param>
    /// <param name="dryRun">Whether to keep nothing.</param>
    /// <returns>What became of them.</returns>
    private static async Task<ProblemUpload> UploadAsync(
        IPreGradingUploadService service, PreGradingResults results, bool dryRun) =>
        // The one outcome of the one file
        Assert.Single(await service.UploadAsync(GroupSlug, [results], dryRun));
}

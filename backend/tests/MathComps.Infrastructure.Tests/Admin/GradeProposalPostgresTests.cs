using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;

namespace MathComps.Infrastructure.Tests.Admin;

/// <summary>
/// Integration tests for what the AI proposes to graders, against a real PostgreSQL database: what the reply for one
/// graded student carries, and what the tables refuse to hold.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class GradeProposalPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IAdminDefenseReviewService>(fixture)
{
    /// <summary>
    /// When the graded students' clocks started.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When the first grading run of each problem finished.
    /// </summary>
    private static readonly DateTimeOffset _firstRunAt = _startedAt.AddDays(10);

    /// <summary>
    /// The grader reading the replies.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// The student with a proposal on each of the round's problems.
    /// </summary>
    private readonly Guid _aliceId = Guid.CreateVersion7();

    /// <summary>
    /// The student with no proposal.
    /// </summary>
    private readonly Guid _bobId = Guid.CreateVersion7();

    /// <summary>
    /// The round's first problem.
    /// </summary>
    private readonly Guid _firstProblemId = Guid.CreateVersion7();

    /// <summary>
    /// The round's second problem.
    /// </summary>
    private readonly Guid _secondProblemId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's earlier conversation about the first problem.
    /// </summary>
    private readonly Guid _earlierSessionId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's later conversation about it.
    /// </summary>
    private readonly Guid _laterSessionId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's proposal on the first problem.
    /// </summary>
    private readonly Guid _proposalId = Guid.CreateVersion7();

    /// <summary>
    /// The examiner's reply in the earlier conversation.
    /// </summary>
    private Guid _earlierReplyId;

    /// <summary>
    /// The student's answer to that reply.
    /// </summary>
    private Guid _earlierAnswerId;

    /// <summary>
    /// The examiner's reply in the later conversation.
    /// </summary>
    private Guid _laterReplyId;

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The reader of the organizations' lists
        services.AddOrganizationMembers();

        // The hosted competitions' note window
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // With no grace after an entry ends
        services.Configure<HostedNoteWindowOptions>(options => options.GraceMinutes = 0);

        // The bounds the review service is built with
        services.AddPaginationOptions();

        // The names the taxonomy goes by
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();

        // The service under test
        services.AddScoped<IAdminDefenseReviewService, AdminDefenseReviewService>();
    }

    /// <summary>
    /// The reply carries the proposal with its mark and help added up from its points, each list of points in the
    /// proposal's order, and the messages and remarks in the order the conversations hold them.
    /// </summary>
    [Fact]
    public Task The_reply_carries_the_proposal_with_its_sums() => RunTestAsync(async service =>
    {
        // Alice on the first problem, as a grader reads her
        var read = await service.GetStudentConversationsAsync(
            _graderId, _aliceId, new ProblemTarget(_firstProblemId));

        // Her proposal
        var proposal = Assert.IsType<GradeProposalDto>(read.Grading?.Proposal);

        // With its run's scheme, nothing newer
        Assert.Equal(new GradeSchemeDto("First scheme.", _firstRunAt), proposal.Scheme);
        Assert.Null(proposal.NewerScheme);

        // And what it says about the solution as a whole
        Assert.Equal(
            ("Summary.", "Could be 3.", "Ideas."),
            (proposal.Summary, proposal.NeedsDecision, proposal.FeedbackIdeas));

        // Every scoring point adds to the mark, and the examiner's to the help
        Assert.Equal((4, 1), (proposal.Mark, proposal.Help));

        // Her own points, in the proposal's order
        Assert.Equal(
            [(2, "Base case."), (1, "Parity.")],
            proposal.TheirWork.Select(point => (point.Points, point.Text)));

        // The examiner's point
        Assert.Equal([(1, "Divisibility.")], proposal.ExaminerHelp.Select(point => (point.Points, point.Text)));

        // What is missing
        var missing = Assert.Single(proposal.Missing);

        // The case she left out
        Assert.Equal("The last case.", missing.Text);

        // The earlier conversation's message comes first, however the links were written
        Assert.Equal(
            [
                new GradeProposalTurnDto(_earlierSessionId, _earlierAnswerId, 2),
                new GradeProposalTurnDto(_laterSessionId, _laterReplyId, 1),
            ],
            proposal.TheirWork[0].Turns);

        // Remarks in the same order, each on its reply
        Assert.Equal(
            [
                new GradeProposalRemarkDto(
                    new GradeProposalTurnDto(_earlierSessionId, _earlierReplyId, 1),
                    DefenseReportCategory.GaveAway,
                    "Gave the step away."),
                new GradeProposalRemarkDto(
                    new GradeProposalTurnDto(_laterSessionId, _laterReplyId, 1),
                    DefenseReportCategory.Tone,
                    "Curt."),
            ],
            proposal.Remarks);
    });

    /// <summary>
    /// A proposal belongs to one student on one problem, so each reply carries its own and a student without one
    /// gets none.
    /// </summary>
    [Fact]
    public Task A_reply_carries_only_its_own_proposal() => RunTestAsync(async service =>
    {
        // Alice on the second problem
        var second = await service.GetStudentConversationsAsync(
            _graderId, _aliceId, new ProblemTarget(_secondProblemId));

        // Under that problem's scheme
        Assert.Equal("Second scheme.", second.Grading?.Proposal?.Scheme.Text);

        // Bob on the first problem, graded like her
        var bob = await service.GetStudentConversationsAsync(
            _graderId, _bobId, new ProblemTarget(_firstProblemId));

        // Graded all the same
        Assert.NotNull(bob.Grading);

        // With nothing proposed
        Assert.Null(bob.Grading.Proposal);
    });

    /// <summary>
    /// A solution's proposal is the newest run's that has one for it. Its scheme is dated from the first of the
    /// unbroken stretch of runs that graded by its text. The problem's scheme comes with it only once that says
    /// something else.
    /// </summary>
    [Fact]
    public Task The_reply_carries_the_newest_proposal_and_how_its_scheme_stands() => RunTestAsync(async service =>
    {
        // Alice as a grader reads her
        async Task<GradeProposalDto> ReadAliceAsync()
        {
            // Her conversations on the first problem with their grading
            var read = await service.GetStudentConversationsAsync(
                _graderId, _aliceId, new ProblemTarget(_firstProblemId));

            // What is proposed for her
            return Assert.IsType<GradeProposalDto>(read.Grading?.Proposal);
        }

        // A second run by the same scheme, proposing for Alice again
        await AddFirstProblemRunAsync("First scheme.", day: 1, aliceSummary: "Second look.");

        // The second run's proposal, its scheme standing since the first
        var unchanged = await ReadAliceAsync();
        Assert.Equal("Second look.", unchanged.Summary);
        Assert.Equal(new GradeSchemeDto("First scheme.", _firstRunAt), unchanged.Scheme);
        Assert.Null(unchanged.NewerScheme);

        // A run by another scheme, with nothing for her
        await AddFirstProblemRunAsync("Third scheme.", day: 2, aliceSummary: null);

        // The proposal she had, now beside the scheme that came after it
        var overtaken = await ReadAliceAsync();
        Assert.Equal("Second look.", overtaken.Summary);
        Assert.Equal(new GradeSchemeDto("First scheme.", _firstRunAt), overtaken.Scheme);
        Assert.Equal(new GradeSchemeDto("Third scheme.", _firstRunAt.AddDays(2)), overtaken.NewerScheme);

        // A run back by the first text
        await AddFirstProblemRunAsync("First scheme.", day: 3, aliceSummary: null);

        // Nothing newer to say, and the text stands since it came back
        var returned = await ReadAliceAsync();
        Assert.Equal(new GradeSchemeDto("First scheme.", _firstRunAt.AddDays(3)), returned.Scheme);
        Assert.Null(returned.NewerScheme);

        // A run proposing for her by yet another scheme
        await AddFirstProblemRunAsync("Fifth scheme.", day: 4, aliceSummary: "Third look.");

        // Its proposal, under its own scheme
        var remarked = await ReadAliceAsync();
        Assert.Equal("Third look.", remarked.Summary);
        Assert.Equal(new GradeSchemeDto("Fifth scheme.", _firstRunAt.AddDays(4)), remarked.Scheme);
        Assert.Null(remarked.NewerScheme);
    });

    /// <summary>
    /// A remark names a way one of the examiner's replies went wrong, so the database takes none on a student's
    /// message and none filed as praise.
    /// </summary>
    [Fact]
    public async Task A_remark_sits_only_on_a_failing_reply_of_the_examiner()
    {
        // On the student's answer
        Assert.Equal(
            "fk_grade_proposal_remarks_defense_turns_turn_id_turn_role",
            await RefusedConstraintAsync(context => context.GradeProposalRemarks.Add(
                NewRemark(_earlierAnswerId, DefenseReportCategory.Tone, "Curt."))));

        // Praising a reply
        Assert.Equal(
            "ck_grade_proposal_remark_category_is_failure",
            await RefusedConstraintAsync(context => context.GradeProposalRemarks.Add(
                NewRemark(_earlierReplyId, DefenseReportCategory.Praise, "Kind."))));
    }

    /// <summary>
    /// A point says what it is worth exactly when it scores, so the database takes neither a scoring point without it
    /// nor a missing one with it.
    /// </summary>
    /// <param name="kind">The point's kind.</param>
    /// <param name="points">The points the kind does not take.</param>
    [Theory]
    [InlineData(GradeProposalPointKind.TheirWork, null)]
    [InlineData(GradeProposalPointKind.Missing, 1)]
    public async Task A_point_has_a_worth_exactly_when_it_scores(GradeProposalPointKind kind, int? points) =>
        // The point, refused by the check tying its worth to the kind
        Assert.Equal(
            "ck_grade_proposal_point_points_match_kind",
            await RefusedConstraintAsync(context => context.GradeProposalPoints.Add(new GradeProposalPoint
            {
                ProposalId = _proposalId,
                Position = 10,
                Kind = kind,
                Points = points,
                Text = "Point.",
            })));

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The grader and the students
        context.Users.AddRange(NewUser(_graderId, "Grader"), NewUser(_aliceId, "Alice"), NewUser(_bobId, "Bob"));

        // The season the round sits in
        var season = new Season { Id = Guid.CreateVersion7(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // A group that closed
        var group = NewGroup(context, "mc-graded", _startedAt.AddDays(-5), _startedAt.AddDays(5));

        // Its one round of two problems
        var roundId = Guid.CreateVersion7();
        NewRound(context, season, group, roundId, "mathcomps-advanced-september", _firstProblemId, _secondProblemId);

        // Both students sat it
        var aliceEntry = NewEntry(_aliceId, roundId, _startedAt);
        var bobEntry = NewEntry(_bobId, roundId, _startedAt);
        context.HostedEntries.AddRange(aliceEntry, bobEntry);

        // Alice's earlier conversation: her opening, the examiner's reply and her answer to it
        NewConversation(context, _earlierSessionId, _aliceId, _firstProblemId, _startedAt.AddMinutes(5));
        _earlierReplyId = NewTurn(context, _earlierSessionId, sequence: 1, TranscriptRole.Examiner, _startedAt).Id;
        _earlierAnswerId = NewTurn(context, _earlierSessionId, sequence: 2, TranscriptRole.Candidate, _startedAt).Id;

        // Her later one, as far as the examiner's reply
        NewConversation(context, _laterSessionId, _aliceId, _firstProblemId, _startedAt.AddMinutes(50));
        _laterReplyId = NewTurn(context, _laterSessionId, sequence: 1, TranscriptRole.Examiner, _startedAt).Id;

        // Bob's conversation
        NewConversation(context, Guid.CreateVersion7(), _bobId, _firstProblemId, _startedAt.AddMinutes(5));

        // Submit the conversations, which the proposals point into
        await context.SaveChangesAsync();

        // The first problem's run
        var firstRun = NewRun(_firstProblemId, "First scheme.", _firstRunAt);
        context.PreGradings.Add(firstRun);

        // Alice's proposal out of it
        context.GradeProposals.Add(new GradeProposal
        {
            Id = _proposalId,
            PreGradingId = firstRun.Id,
            EntryId = aliceEntry.Id,
            Summary = "Summary.",
            NeedsDecision = "Could be 3.",
            FeedbackIdeas = "Ideas.",
        });

        // Its points, written out of order, the first resting on a message of each conversation
        NewPoint(context, position: 3, GradeProposalPointKind.TheirWork, points: 1, "Parity.");
        NewPoint(
            context, position: 0, GradeProposalPointKind.TheirWork, points: 2, "Base case.",
            _laterReplyId, _earlierAnswerId);
        NewPoint(context, position: 1, GradeProposalPointKind.Help, points: 1, "Divisibility.");
        NewPoint(context, position: 2, GradeProposalPointKind.Missing, points: null, "The last case.");

        // Its remarks, the later conversation's written first
        context.GradeProposalRemarks.AddRange(
            NewRemark(_laterReplyId, DefenseReportCategory.Tone, "Curt."),
            NewRemark(_earlierReplyId, DefenseReportCategory.GaveAway, "Gave the step away."));

        // The second problem's run
        var secondRun = NewRun(_secondProblemId, "Second scheme.", _firstRunAt);
        context.PreGradings.Add(secondRun);

        // Alice's proposal out of that one, with nothing to add beyond its summary
        context.GradeProposals.Add(new GradeProposal
        {
            PreGradingId = secondRun.Id,
            EntryId = aliceEntry.Id,
            Summary = "Nothing yet.",
            NeedsDecision = null,
            FeedbackIdeas = null,
        });

        // Submit the proposals
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Builds one problem's grading run.
    /// </summary>
    /// <param name="problemId"><inheritdoc cref="PreGrading.ProblemId" path="/summary"/></param>
    /// <param name="scheme"><inheritdoc cref="PreGrading.Scheme" path="/summary"/></param>
    /// <param name="finishedAt"><inheritdoc cref="PreGrading.FinishedAt" path="/summary"/></param>
    /// <returns>The run.</returns>
    private static PreGrading NewRun(Guid problemId, string scheme, DateTimeOffset finishedAt) => new()
    {
        ProblemId = problemId,
        Scheme = scheme,
        GitCommit = new string('a', 40),
        FinishedAt = finishedAt,
    };

    /// <summary>
    /// Writes a later grading run of the first problem, proposing for Alice where it has something to say.
    /// </summary>
    /// <param name="scheme"><inheritdoc cref="PreGrading.Scheme" path="/summary"/></param>
    /// <param name="day">How many days after the first run it finished.</param>
    /// <param name="aliceSummary">The summary of her proposal; null for a run with none for her.</param>
    /// <returns>A task representing the write.</returns>
    private Task AddFirstProblemRunAsync(string scheme, int day, string? aliceSummary) => QueryAsync(async context =>
    {
        // The run
        var run = NewRun(_firstProblemId, scheme, _firstRunAt.AddDays(day));
        context.PreGradings.Add(run);

        // Her proposal out of it
        if (aliceSummary is not null)
            context.GradeProposals.Add(new GradeProposal
            {
                PreGradingId = run.Id,
                EntryId = await context.HostedEntries
                    .Where(entry => entry.UserId == _aliceId)
                    .Select(entry => entry.Id)
                    .SingleAsync(),
                Summary = aliceSummary,
                NeedsDecision = null,
                FeedbackIdeas = null,
            });

        // Submit them
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Builds one remark of Alice's proposal on the first problem.
    /// </summary>
    /// <param name="turnId"><inheritdoc cref="GradeProposalRemark.TurnId" path="/summary"/></param>
    /// <param name="category"><inheritdoc cref="GradeProposalRemark.Category" path="/summary"/></param>
    /// <param name="text"><inheritdoc cref="GradeProposalRemark.Text" path="/summary"/></param>
    /// <returns>The remark.</returns>
    private GradeProposalRemark NewRemark(Guid turnId, DefenseReportCategory category, string text) => new()
    {
        ProposalId = _proposalId,
        TurnId = turnId,
        Category = category,
        Text = text,
    };

    /// <summary>
    /// Tracks one point of Alice's proposal on the first problem, resting on the messages given.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="position"><inheritdoc cref="GradeProposalPoint.Position" path="/summary"/></param>
    /// <param name="kind"><inheritdoc cref="GradeProposalPoint.Kind" path="/summary"/></param>
    /// <param name="points"><inheritdoc cref="GradeProposalPoint.Points" path="/summary"/></param>
    /// <param name="text"><inheritdoc cref="GradeProposalPoint.Text" path="/summary"/></param>
    /// <param name="turnIds">The messages it rests on.</param>
    private void NewPoint(
        MathCompsDbContext context, int position, GradeProposalPointKind kind, int? points, string text,
        params Guid[] turnIds)
    {
        // The point
        var point = new GradeProposalPoint
        {
            ProposalId = _proposalId,
            Position = position,
            Kind = kind,
            Points = points,
            Text = text,
        };
        context.GradeProposalPoints.Add(point);

        // What it rests on
        context.GradeProposalPointTurns.AddRange(
            turnIds.Select(turnId => new GradeProposalPointTurn { PointId = point.Id, TurnId = turnId }));
    }

    /// <summary>
    /// Writes a row the database should refuse, and says which constraint did.
    /// </summary>
    /// <param name="write">Tracks the row.</param>
    /// <returns>The refusing constraint's name.</returns>
    private async Task<string?> RefusedConstraintAsync(Action<MathCompsDbContext> write)
    {
        // The save, expected to fail
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(context =>
        {
            // The row
            write(context);

            // Submit it
            return context.SaveChangesAsync();
        }));

        // The constraint Postgres named
        return Assert.IsType<PostgresException>(refused.InnerException).ConstraintName;
    }
}

using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.Contracts.Competitions;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Admin;

/// <summary>
/// Integration tests for <see cref="AdminGradingService"/> against a real PostgreSQL database: who a group's board
/// grades and which conversations it counts for them, which of a student's conversations one grade is read from as
/// <see cref="AdminDefenseReviewService"/> lists them, how a grade takes a change, keeps every version, and holds
/// two changes sent together, and how a whole problem is made final at once.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class AdminGradingServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IAdminGradingService>(fixture)
{
    /// <summary>
    /// What addresses the graded group.
    /// </summary>
    private const string GradedSlug = "mc-graded";

    /// <summary>
    /// What addresses the practice group.
    /// </summary>
    private const string PracticeSlug = "mc-practice";

    /// <summary>
    /// How long a note stays open after an entry ends, in minutes, set apart from the default and from every clock
    /// length.
    /// </summary>
    private const int NoteGraceMinutes = 25;

    /// <summary>
    /// When every seeded clock started, days before the graded group closed.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When the graded group closed, after which its problems are anybody's to practise on.
    /// </summary>
    private static readonly DateTimeOffset _closesAt = new(2026, 9, 20, 22, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The grader making most of the changes.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// A second grader, so a version can be told apart by who wrote it.
    /// </summary>
    private readonly Guid _otherGraderId = Guid.CreateVersion7();

    /// <summary>
    /// A student who sat the advanced round and handed in an hour into the clock.
    /// </summary>
    private readonly Guid _aliceId = Guid.CreateVersion7();

    /// <summary>
    /// A student who sat the advanced round until the clock ran out.
    /// </summary>
    private readonly Guid _bobId = Guid.CreateVersion7();

    /// <summary>
    /// A student who gave the advanced round up to read its problems.
    /// </summary>
    private readonly Guid _carolId = Guid.CreateVersion7();

    /// <summary>
    /// Somebody already preparing the competitions when they sat the advanced round, which made it a preparer's run.
    /// </summary>
    private readonly Guid _preparerId = Guid.CreateVersion7();

    /// <summary>
    /// A student who sat the elementary round, and the practice one besides.
    /// </summary>
    private readonly Guid _danId = Guid.CreateVersion7();

    /// <summary>
    /// A student who never entered, and practised on an advanced problem once the group had closed.
    /// </summary>
    private readonly Guid _strangerId = Guid.CreateVersion7();

    /// <summary>
    /// The graded group's elementary round.
    /// </summary>
    private readonly Guid _elementaryRoundId = Guid.CreateVersion7();

    /// <summary>
    /// The graded group's advanced round.
    /// </summary>
    private readonly Guid _advancedRoundId = Guid.CreateVersion7();

    /// <summary>
    /// The advanced round's first problem, the one most conversations are about.
    /// </summary>
    private readonly Guid _advancedFirstId = Guid.CreateVersion7();

    /// <summary>
    /// The advanced round's second problem.
    /// </summary>
    private readonly Guid _advancedSecondId = Guid.CreateVersion7();

    /// <summary>
    /// The elementary round's first problem.
    /// </summary>
    private readonly Guid _elementaryFirstId = Guid.CreateVersion7();

    /// <summary>
    /// The elementary round's second problem.
    /// </summary>
    private readonly Guid _elementarySecondId = Guid.CreateVersion7();

    /// <summary>
    /// The practice round's only problem.
    /// </summary>
    private readonly Guid _practiceProblemId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's entry into the advanced round.
    /// </summary>
    private readonly Guid _aliceEntryId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's first conversation about the advanced round's first problem, started ten minutes in.
    /// </summary>
    private readonly Guid _aliceFirstSessionId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's second conversation about the advanced round's first problem, started half an hour in.
    /// </summary>
    private readonly Guid _aliceSecondSessionId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's third conversation about the advanced round's first problem, started half an hour after she handed in.
    /// </summary>
    private readonly Guid _aliceLateSessionId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The reader of the organizations' lists: when a student started preparing the competitions, and which
        // organizations a grader is on.
        services.AddOrganizationMembers();

        // The service under test.
        services.AddScoped<IAdminGradingService, AdminGradingService>();

        // The hosted competitions' note window.
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // How long a note about a solution stays open.
        services.Configure<HostedNoteWindowOptions>(options => options.GraceMinutes = NoteGraceMinutes);

        // The test site, which a results mail links into.
        services.AddSiteSettings(new ConfigurationBuilder().AddInMemoryCollection(TestSite.Configuration).Build());

        // The writer of the mail a finalize sends once a round is graded.
        services.AddScoped<IResultsMailWriter, ResultsMailWriter>();

        // The bounds the review service is built with.
        services.AddPaginationOptions();

        // The service listing a student's conversations on a problem with their grading.
        services.AddScoped<IAdminDefenseReviewService, AdminDefenseReviewService>();

        // The names a group is called by.
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();
    }

    /// <summary>
    /// The board sets out each competition of the group, its problems in order, and every graded entrant who spoke
    /// about one of those problems, each on every problem, counting only the conversations each entrant started while
    /// their entry counted: Alice's third conversation came after she handed in, her practice on the second problem
    /// after the close, and Bob's second after his clock ran out. Each entrant carries when their clock started,
    /// when they handed in, when their notes close, and how far into their own clock they last wrote about each
    /// problem while the entry counted, summed, with where they compete from and where they were in school when the
    /// group opened.
    /// Nobody holds a grade yet.
    /// </summary>
    [Fact]
    public Task The_board_sets_out_on_every_problem_every_entrant_who_spoke() => RunTestAsync(async service =>
    {
        // Read the graded group's board
        var board = await service.GetBoardAsync(GradedSlug);

        // Both competitions, in the order the taxonomy sets them out
        Assert.Equal(
            [HostedCompetitionCategory.Elementary, HostedCompetitionCategory.Advanced],
            board.Competitions.Select(competition => competition.Category));

        // The advanced competition, second in that order
        var advanced = board.Competitions[1];

        // Carrying the advanced round's id
        Assert.Equal(_advancedRoundId, advanced.RoundId);

        // The advanced round's problems, in order
        Assert.Equal([_advancedFirstId, _advancedSecondId], advanced.Problems.Select(problem => problem.Id));

        // Numbered from one
        Assert.Equal([1, 2], advanced.Problems.Select(problem => problem.Number));

        // Graded are Alice and Bob, by username
        Assert.Equal(["Alice", "Bob"], advanced.Entrants.Select(entrant => entrant.User.Username));

        // Both clocks started when they were seeded to
        Assert.Equal([_startedAt, _startedAt], advanced.Entrants.Select(entrant => entrant.StartedAt));

        // Alice handed in an hour in, and Bob never did
        Assert.Equal([_startedAt.AddMinutes(60), null], advanced.Entrants.Select(entrant => entrant.FinishedAt));

        // Alice's notes close the grace after her hand-in, and Bob's the grace after his three-hour clock ran out
        Assert.Equal(
            [_startedAt.AddMinutes(60 + NoteGraceMinutes), _startedAt.AddMinutes(180 + NoteGraceMinutes)],
            advanced.Entrants.Select(entrant => entrant.NotesCloseAt));

        // Alice finished half an hour in, what she wrote after handing in left out, and Bob just inside his clock,
        // what he wrote past it left out
        Assert.Equal([30d, 170d], advanced.Entrants.Select(entrant => entrant.FinishedAfterSeconds / 60));

        // Alice competes from Slovakia, and Bob never said where from
        Assert.Equal(["SK", null], advanced.Entrants.Select(entrant => entrant.CountryCode));

        // Alice was in her third year of high school when the group opened, and Bob, with no maturita given, past it
        Assert.Equal(
            [new HighSchoolGradeDto(3), new PastHighSchoolDto()],
            advanced.Entrants.Select(entrant => entrant.Grade));

        // Each of them on each problem
        Assert.Equal(4, advanced.Grades.Count);

        // Alice's two conversations inside her entry, the one after her hand-in left out
        Assert.Equal(2, GradeOf(board, _aliceId, _advancedFirstId).ConversationCount);

        // None of Alice's on the second problem, her practice after the close left out
        Assert.Equal(0, GradeOf(board, _aliceId, _advancedSecondId).ConversationCount);

        // Bob held nothing on the first problem
        Assert.Equal(0, GradeOf(board, _bobId, _advancedFirstId).ConversationCount);

        // Bob's one conversation just inside his clock, the one just past it left out
        Assert.Equal(1, GradeOf(board, _bobId, _advancedSecondId).ConversationCount);

        // The elementary competition grades Dan alone
        Assert.Equal([_danId], board.Competitions[0].Entrants.Select(entrant => entrant.User.Id));

        // Dan's one conversation on its first problem
        Assert.Equal(1, GradeOf(board, _danId, _elementaryFirstId).ConversationCount);

        // None of Dan's on its second
        Assert.Equal(0, GradeOf(board, _danId, _elementarySecondId).ConversationCount);

        // And nobody has graded anything yet
        Assert.All(
            board.Competitions.SelectMany(competition => competition.Grades),
            summary => Assert.Null(summary.Grade));
    });

    /// <summary>
    /// The board names its group by the node its first round runs under, in every language, says when the group
    /// took entries, and how long its clocks run.
    /// </summary>
    [Fact]
    public Task The_board_names_its_group_and_the_terms_it_runs_on() => RunTestAsync(async service =>
    {
        // Read the graded group's board
        var board = await service.GetBoardAsync(GradedSlug);

        // The names the taxonomy gives its nodes
        var localization = new MetadataLocalizationService();

        // What it calls the node the first round runs under, language by language
        var expected = Enum.GetValues<Language>().ToDictionary(
            language => language,
            language => localization.GetNodeShortName(language, "mathcomps-elementary-september"));

        // The board names its group that
        Assert.Equal(expected, board.Name);

        // No language leaves it blank
        Assert.All(board.Name.Values, name => Assert.NotEqual(string.Empty, name));

        // Opened when the group was seeded to open
        Assert.Equal(_startedAt.AddDays(-5), board.OpensAt);

        // Closed when the group was seeded to close
        Assert.Equal(_closesAt, board.ClosesAt);

        // And its clocks run as long as the group was seeded with
        Assert.Equal(180, board.ClockMinutes);
    });

    /// <summary>
    /// Only a run held to the gates is graded: an entry given up for the problems is no run whatever was argued
    /// under it, a preparer's run is nobody's to grade, and a student who never entered is no entrant however much they
    /// practised afterwards.
    /// </summary>
    [Fact]
    public Task Nobody_but_an_entrant_held_to_the_gates_is_on_the_board() => RunTestAsync(async service =>
    {
        // Read the graded group's board
        var board = await service.GetBoardAsync(GradedSlug);

        // Everybody it grades, across every competition
        var graded = board.Competitions
            .SelectMany(competition => competition.Entrants)
            .Select(entrant => entrant.User.Id)
            .ToList();

        // Not Carol, who gave her entry up
        Assert.DoesNotContain(_carolId, graded);

        // Not the preparer, whose run nobody grades
        Assert.DoesNotContain(_preparerId, graded);

        // Not the stranger, who never entered
        Assert.DoesNotContain(_strangerId, graded);
    });

    /// <summary>
    /// A graded group whose only competition runs at no level has a board all the same, the competition on it
    /// naming no level, since there is no sibling to tell it apart from.
    /// </summary>
    [Fact]
    public Task A_groups_sole_competition_is_graded_at_no_level() => RunTestAsync(async service =>
    {
        // The round of a closed group of one competition, sitting outside the levels
        var roundId = Guid.CreateVersion7();

        // The round's one problem
        var problemId = Guid.CreateVersion7();

        // Bob's entry and conversation in that round, in a group of its own
        await QueryAsync(async context =>
        {
            // A season of its own, since the seeded one already holds the practice node's round
            var season = new Season { Id = Guid.NewGuid(), StartYear = 2027, EditionNumber = 77 };
            context.Seasons.Add(season);

            // The group, closed like the graded one
            var group = NewGroup(context, "mc-sole", _startedAt.AddDays(-5), _closesAt);

            // Its one round, under a node at no level
            NewRound(context, season, group, roundId, "mathcomps-practice", problemId);

            // Bob sat it
            context.HostedEntries.Add(NewEntry(_bobId, roundId, _startedAt));

            // Bob arguing its problem inside his clock
            NewConversation(context, Guid.CreateVersion7(), _bobId, problemId, _startedAt.AddMinutes(20));

            // Save the group, its round, the entry and the conversation
            await context.SaveChangesAsync();
        });

        // Read the group's board
        var board = await service.GetBoardAsync("mc-sole");

        // One competition, the round, at no level
        var competition = Assert.Single(board.Competitions);
        Assert.Equal(roundId, competition.RoundId);
        Assert.Null(competition.Category);

        // Grading Bob, who spoke in it
        Assert.Equal(_bobId, Assert.Single(competition.Entrants).User.Id);
    });

    /// <summary>
    /// A slug naming no graded group has no board: the practice group never closes and grades nobody, and a slug
    /// naming nothing names nothing.
    /// </summary>
    [Fact]
    public Task A_slug_naming_no_graded_group_has_no_board() => RunTestAsync(async service =>
    {
        // The practice group is refused
        await Assert.ThrowsAsync<HostedGroupNotFoundException>(
            () => service.GetBoardAsync(PracticeSlug));

        // A slug naming no group at all is refused
        await Assert.ThrowsAsync<HostedGroupNotFoundException>(
            () => service.GetBoardAsync("mc-nowhere"));
    });

    /// <summary>
    /// A student's conversations on a problem are listed oldest first, the one started after the hand-in too, while
    /// only those started inside the entry count toward the grade. The entry ends at the hand-in, and its notes close
    /// the grace after it. What the student said about their solution comes along, nothing where they said nothing,
    /// and no grade while nobody has given one.
    /// </summary>
    [Fact]
    public Task A_grade_counts_only_the_listed_conversations_started_inside_the_entry() => RunTestAsync(async _ =>
    {
        // Read Alice's conversations on the first advanced problem
        var read = await ReadConversationsAsync(_aliceId, _advancedFirstId);

        // All three, oldest first, each when she started it
        Assert.Equal(
            [
                new AuthorConversationDto(_aliceFirstSessionId, _startedAt.AddMinutes(10)),
                new AuthorConversationDto(_aliceSecondSessionId, _startedAt.AddMinutes(30)),
                new AuthorConversationDto(_aliceLateSessionId, _startedAt.AddMinutes(90)),
            ],
            read.Conversations);

        // Graded, since her entry is
        Assert.NotNull(read.Grading);

        // Counting the two from inside the entry, the one after her hand-in left out
        Assert.Equal([_aliceFirstSessionId, _aliceSecondSessionId], read.Grading.CountingConversationIds);

        // Ended by her hand-in, well ahead of her clock
        Assert.Equal(_startedAt.AddMinutes(60), read.Grading.EndedAt);

        // Her notes closing the grace after her hand-in
        Assert.Equal(_startedAt.AddMinutes(60 + NoteGraceMinutes), read.Grading.NotesCloseAt);

        // What she said about her solution
        Assert.Equal("The second case is complete.", read.Grading.SelfAssessment?.Comment);

        // Stamped with when she last changed it
        Assert.Equal(_startedAt.AddMinutes(55), read.Grading.SelfAssessment?.UpdatedAt);

        // Nothing graded yet
        Assert.Null(read.Grading.Grade);

        // Her conversations on the problem she said nothing about
        var other = await ReadConversationsAsync(_aliceId, _advancedSecondId);

        // Graded all the same
        Assert.NotNull(other.Grading);

        // With nothing she said to carry
        Assert.Null(other.Grading.SelfAssessment);
    });

    /// <summary>
    /// A student nobody grades on a problem still has their conversations on it listed, with no grading: an entry
    /// given up, a preparer's run, a student who never entered, and the practice group.
    /// </summary>
    [Fact]
    public Task A_student_nobody_grades_has_their_conversations_listed_ungraded() => RunTestAsync(async _ =>
    {
        // A function which finds a student's conversations on a problem listed, and graded by nobody
        async Task AssertListedUngradedAsync(Guid userId, Guid problemId)
        {
            // Their conversations on the problem
            var read = await ReadConversationsAsync(userId, problemId);

            // Listed all the same
            Assert.NotEmpty(read.Conversations);

            // With no grading
            Assert.Null(read.Grading);
        }

        // Carol gave her entry up
        await AssertListedUngradedAsync(_carolId, _advancedFirstId);

        // The preparer's run, which nobody grades
        await AssertListedUngradedAsync(_preparerId, _advancedFirstId);

        // The stranger never entered
        await AssertListedUngradedAsync(_strangerId, _advancedFirstId);

        // Dan's practice run grades nothing
        await AssertListedUngradedAsync(_danId, _practiceProblemId);
    });

    /// <summary>
    /// A student who starts preparing the competitions once the group has closed keeps their grading where it was.
    /// </summary>
    [Fact]
    public Task Starting_to_prepare_after_the_close_leaves_the_grading_as_it_was() => RunTestAsync(async _ =>
    {
        // Alice put on the MathComps organization's list three days after the group closed
        await QueryAsync(async context =>
        {
            // Alice's address
            SelectionSeed.NewMember(context, "alice@example.com", _closesAt.AddDays(3));

            // Commit it
            await context.SaveChangesAsync();
        });

        // Her conversations on the first problem
        var read = await ReadConversationsAsync(_aliceId, _advancedFirstId);

        // Graded all the same
        Assert.NotNull(read.Grading);
    });

    /// <summary>
    /// A grade nobody gives, such as one for an entry given up or for a problem the student said nothing about
    /// while their entry counted, is refused and leaves no version.
    /// </summary>
    [Fact]
    public Task A_grade_nobody_gives_is_refused() => RunTestAsync(async service =>
    {
        // A mark for Carol, who gave her entry up
        await Assert.ThrowsAsync<HostedGradeTargetException>(
            () => service.UpdateGradeAsync(_graderId, _advancedFirstId, _carolId, WithMark(3)));

        // A mark for Alice on the problem she argued only after the group closed
        await Assert.ThrowsAsync<HostedGradeTargetException>(
            () => service.UpdateGradeAsync(_graderId, _advancedSecondId, _aliceId, WithMark(3)));

        // The refused write left no version
        Assert.Equal(0, await CountGradeRowsAsync());
    });

    /// <summary>
    /// The first change writes the grade, carrying the grader who made it, and both the board and the student's
    /// conversations on the problem hand it back as it stands.
    /// </summary>
    [Fact]
    public Task The_first_change_writes_the_grade_with_its_grader() => RunTestAsync(async service =>
    {
        // A mark for Alice's first problem
        var grade = await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(5));

        // Handed back
        Assert.NotNull(grade);

        // Carrying the mark
        Assert.Equal(5, grade.Mark);

        // No help
        Assert.Equal(0, grade.Help);

        // No comment
        Assert.Equal(string.Empty, grade.InternalComment);

        // Not settled
        Assert.False(grade.IsFinal);

        // Written by the grader who made it
        Assert.Equal(_graderId, grade.UpdatedBy.Id);

        // The grader is named by their username
        Assert.Equal("Grader", grade.UpdatedBy.Username);

        // The graded group's board, read after the change
        var board = await service.GetBoardAsync(GradedSlug);

        // The board carries the grade for Alice's first problem
        Assert.Equal(grade, GradeOf(board, _aliceId, _advancedFirstId).Grade);

        // Alice's conversations on the problem, read after the change
        var read = await ReadConversationsAsync(_aliceId, _advancedFirstId);

        // Which carry the grade too
        Assert.Equal(grade, read.Grading?.Grade);
    });

    /// <summary>
    /// A change carries only what changed, so a comment saved after a mark and its help were set and the grade
    /// settled leaves all three standing.
    /// </summary>
    [Fact]
    public Task A_comment_saved_after_a_mark_keeps_the_mark() => RunTestAsync(async service =>
    {
        // A mark and its help, settled
        await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(4), 2, null, true));

        // Then a comment on its own
        var grade = await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(InternalComment: "Clean second half."));

        // Handed back
        Assert.NotNull(grade);

        // The mark still standing
        Assert.Equal(4, grade.Mark);

        // The help still standing
        Assert.Equal(2, grade.Help);

        // Still settled
        Assert.True(grade.IsFinal);

        // The comment on top of them
        Assert.Equal("Clean second half.", grade.InternalComment);
    });

    /// <summary>
    /// Every change is kept as its own version with the grader who made it, and the grade reads as whoever changed
    /// it last.
    /// </summary>
    [Fact]
    public Task Every_change_is_kept_with_its_grader() => RunTestAsync(async service =>
    {
        // One grader marks it
        await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(3));

        // And another moves the mark
        var grade = await service.UpdateGradeAsync(_otherGraderId, _advancedFirstId, _aliceId, WithMark(4));

        // Handed back
        Assert.NotNull(grade);

        // Reading as the second grader's
        Assert.Equal(_otherGraderId, grade.UpdatedBy.Id);

        // Every version written, oldest first
        var versions = await QueryValueAsync(context => context.HostedGrades
            .OrderBy(version => version.CreatedAt)
            .Select(version => new { version.AuthorId, version.Mark })
            .ToListAsync());

        // Both kept, each with its own grader
        Assert.Equal(
            [(_graderId, 3), (_otherGraderId, 4)],
            versions.Select(version => (version.AuthorId, version.Mark)));
    });

    /// <summary>
    /// A change that leaves the grade as it was writes no version, so resending a grade as it stands does not pad
    /// the history, and the grade stays the first grader's even when another resends it. Where nobody has graded
    /// the student on the problem, there is then still no grade to hand back.
    /// </summary>
    [Fact]
    public Task A_change_that_moves_nothing_writes_nothing() => RunTestAsync(async service =>
    {
        // A mark
        await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(3));

        // The same mark again, from another grader
        var grade = await service.UpdateGradeAsync(_otherGraderId, _advancedFirstId, _aliceId, WithMark(3));

        // One version written
        Assert.Equal(1, await CountGradeRowsAsync());

        // The grade still the first grader's
        Assert.Equal(_graderId, grade?.UpdatedBy.Id);

        // An empty comment where nobody has graded Bob on the second problem
        var nothing = await service.UpdateGradeAsync(
            _graderId, _advancedSecondId, _bobId, new UpdateGradeRequest(InternalComment: string.Empty));

        // Still no grade to hand back
        Assert.Null(nothing);

        // No second version written
        Assert.Equal(1, await CountGradeRowsAsync());
    });

    /// <summary>
    /// Help is a part of the mark, so lowering the mark below it pulls the help down with it.
    /// </summary>
    [Fact]
    public Task Lowering_the_mark_pulls_the_help_down() => RunTestAsync(async service =>
    {
        // Five, three of them from the examiner
        await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(5), 3));

        // The mark lowered to two
        var grade = await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(2));

        // Handed back
        Assert.NotNull(grade);

        // Carrying the lowered mark
        Assert.Equal(2, grade.Mark);

        // The help pulled down to all of it
        Assert.Equal(2, grade.Help);
    });

    /// <summary>
    /// Taking the mark back leaves no help, while what was written stays.
    /// </summary>
    [Fact]
    public Task Taking_the_mark_back_clears_the_help() => RunTestAsync(async service =>
    {
        // A five with help and a comment
        await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(5), 1, "Solid."));

        // The mark taken back
        var grade = await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(null));

        // Handed back
        Assert.NotNull(grade);

        // No mark
        Assert.Null(grade.Mark);

        // No help
        Assert.Equal(0, grade.Help);

        // The comment still there
        Assert.Equal("Solid.", grade.InternalComment);
    });

    /// <summary>
    /// Final is one-way: unsettling a final grade or taking its mark back is refused and writes nothing, while
    /// correcting its mark keeps it final.
    /// </summary>
    [Fact]
    public Task A_final_grade_cannot_be_taken_back() => RunTestAsync(async service =>
    {
        // A function which sends a change to Alice's grade on the first advanced problem
        Task<GradeDto?> Change(UpdateGradeRequest change) =>
            service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, change);

        // A settled five
        await Change(new UpdateGradeRequest(new GradeMarkChange(5), IsFinal: true));

        // Unsettling it is refused
        await Assert.ThrowsAsync<HostedGradeFinalException>(() => Change(new UpdateGradeRequest(IsFinal: false)));

        // Taking its mark back is refused
        await Assert.ThrowsAsync<HostedGradeFinalException>(() => Change(WithMark(null)));

        // Neither wrote a version
        Assert.Equal(1, await CountGradeRowsAsync());

        // The mark corrected
        var corrected = await Change(WithMark(3));

        // Carrying the new mark, still final
        Assert.Equal((3, true), (corrected?.Mark, corrected?.IsFinal));
    });

    /// <summary>
    /// A grade goes final only once its student's notes close, the grace counted from the hand-in: refused a minute
    /// before, on its own or together with a mark, and taken a minute after, though the clock the student handed in
    /// ahead of would still be running then.
    /// </summary>
    [Fact]
    public Task A_grade_goes_final_only_once_the_notes_close() => RunTestAsync(async service =>
    {
        // A function which sends a change to Alice's grade on the first advanced problem
        Task<GradeDto?> Change(UpdateGradeRequest change) =>
            service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, change);

        // Alice handed in a minute short of the grace ago
        await MoveAlicesHandInAsync(NoteGraceMinutes - 1);

        // A four, which needs no closed notes
        await Change(WithMark(4));

        // Settling it is refused
        await Assert.ThrowsAsync<HostedGradeNotesOpenException>(() => Change(new UpdateGradeRequest(IsFinal: true)));

        // A new five made final in the same change is refused too
        await Assert.ThrowsAsync<HostedGradeNotesOpenException>(
            () => Change(new UpdateGradeRequest(new GradeMarkChange(5), IsFinal: true)));

        // Only the four was written
        Assert.Equal(1, await CountGradeRowsAsync());

        // Alice handed in a minute past the grace ago
        await MoveAlicesHandInAsync(NoteGraceMinutes + 1);

        // Settling the four
        var grade = await Change(new UpdateGradeRequest(IsFinal: true));

        // Now taken
        Assert.Equal((4, true), (grade?.Mark, grade?.IsFinal));
    });

    /// <summary>
    /// A change leaving a grade that breaks its rules is refused and writes nothing: a mark past the ceiling or
    /// below nothing, help below nothing or beyond the mark whether sent with it or standing against it, help
    /// without a mark, and settling no mark. Help of nothing without a mark is no break, since a blank grade
    /// already holds that help, and neither is settling a zero, which is a mark like any other.
    /// </summary>
    [Fact]
    public Task A_change_breaking_the_rules_is_refused() => RunTestAsync(async service =>
    {
        // A function which sends a change to Alice's grade on the first advanced problem
        Task<GradeDto?> Change(UpdateGradeRequest change) =>
            service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, change);

        // A mark past the ceiling
        await Assert.ThrowsAsync<HostedGradeValueException>(() => Change(WithMark(HostedGrade.MaxMark + 1)));

        // A mark below nothing
        await Assert.ThrowsAsync<HostedGradeValueException>(() => Change(WithMark(-1)));

        // Help below nothing
        await Assert.ThrowsAsync<HostedGradeValueException>(
            () => Change(new UpdateGradeRequest(new GradeMarkChange(2), -1)));

        // Help beyond the mark sent with it
        await Assert.ThrowsAsync<HostedGradeValueException>(
            () => Change(new UpdateGradeRequest(new GradeMarkChange(2), 3)));

        // Help without a mark
        await Assert.ThrowsAsync<HostedGradeValueException>(() => Change(new UpdateGradeRequest(Help: 1)));

        // Settling no mark
        await Assert.ThrowsAsync<HostedGradeValueException>(
            () => Change(new UpdateGradeRequest(null, null, null, true)));

        // Help of nothing without a mark passes, as a change that moves nothing
        Assert.Null(await Change(new UpdateGradeRequest(Help: 0)));

        // None of those changes wrote a version
        Assert.Equal(0, await CountGradeRowsAsync());

        // A two standing
        await Change(WithMark(2));

        // Help beyond the standing two is refused
        await Assert.ThrowsAsync<HostedGradeValueException>(() => Change(new UpdateGradeRequest(Help: 3)));

        // The two's version is the only one written
        Assert.Equal(1, await CountGradeRowsAsync());

        // A zero, settled
        var zero = await Change(new UpdateGradeRequest(new GradeMarkChange(0), null, null, true));

        // The zero stands settled, as given
        Assert.Equal((0, true), (zero?.Mark, zero?.IsFinal));
    });

    /// <summary>
    /// A student who sat two rounds of the group is weighed by each round's own clock: their advanced conversation
    /// counts on the advanced problem, and an elementary one held while only the advanced clock ran counts nowhere,
    /// on the board or among the conversations a grade is read from. They are graded in both competitions, and
    /// finished in each as far into that round's own clock as they last wrote there.
    /// </summary>
    [Fact]
    public Task A_student_in_two_rounds_is_weighed_by_each_rounds_own_clock() => RunTestAsync(async service =>
    {
        // When Dan's advanced clock starts, a day after the rest
        var advancedStartedAt = _startedAt.AddDays(1);

        // His conversation on the advanced problem
        var advancedSessionId = Guid.CreateVersion7();

        // Dan, who sat the elementary round, sits the advanced one too
        await QueryAsync(async context =>
        {
            // His advanced entry
            context.HostedEntries.Add(new HostedEntry
            {
                UserId = _danId,
                RoundId = _advancedRoundId,
                StartedAt = advancedStartedAt,
            });

            // Arguing an advanced problem inside it
            NewConversation(context, advancedSessionId, _danId, _advancedFirstId, advancedStartedAt.AddMinutes(10));

            // And an elementary one meanwhile, long after his elementary clock ran out
            NewConversation(
                context, Guid.CreateVersion7(), _danId, _elementarySecondId, advancedStartedAt.AddMinutes(20));

            // Submit changes
            await context.SaveChangesAsync();
        });

        // Read the board
        var board = await service.GetBoardAsync(GradedSlug);

        // Dan graded in every competition
        Assert.All(
            board.Competitions,
            competition => Assert.Contains(_danId, competition.Entrants.Select(entrant => entrant.User.Id)));

        // Twenty minutes into his elementary clock, the line written on the advanced one adding nothing, and ten
        // into the advanced one
        Assert.Equal(
            [20d, 10d],
            board.Competitions.Select(competition =>
                competition.Entrants.Single(entrant => entrant.User.Id == _danId).FinishedAfterSeconds / 60));

        // His advanced conversation counted on the advanced problem
        Assert.Equal(1, GradeOf(board, _danId, _advancedFirstId).ConversationCount);

        // The elementary one held on the advanced clock counted for nothing
        Assert.Equal(0, GradeOf(board, _danId, _elementarySecondId).ConversationCount);

        // His conversations on the elementary problem
        var elementary = await ReadConversationsAsync(_danId, _elementarySecondId);

        // Graded, since his elementary entry is
        Assert.NotNull(elementary.Grading);

        // Counting none of them
        Assert.Empty(elementary.Grading.CountingConversationIds);

        // His conversations on the advanced problem
        var advanced = await ReadConversationsAsync(_danId, _advancedFirstId);

        // Graded, since his advanced entry is
        Assert.NotNull(advanced.Grading);

        // Counting the one held on the advanced clock
        Assert.Equal([advancedSessionId], advanced.Grading.CountingConversationIds);
    });

    /// <summary>
    /// A student who sat a round but said nothing about its problems while their entry counted is left off its
    /// board, even where they spoke about one after handing in, and stays on the board of a round they did speak in.
    /// </summary>
    [Fact]
    public Task A_student_who_said_nothing_inside_a_round_is_not_on_its_board() => RunTestAsync(async service =>
    {
        // When Dan's advanced clock starts, a day after the rest
        var advancedStartedAt = _startedAt.AddDays(1);

        // Dan, who sat the elementary round, sits the advanced one too
        await QueryAsync(async context =>
        {
            // His advanced entry, handed in an hour into the clock
            context.HostedEntries.Add(new HostedEntry
            {
                UserId = _danId,
                RoundId = _advancedRoundId,
                StartedAt = advancedStartedAt,
                FinishedAt = advancedStartedAt.AddMinutes(60),
            });

            // His only advanced conversation, started after he handed in
            NewConversation(
                context, Guid.CreateVersion7(), _danId, _advancedFirstId, advancedStartedAt.AddMinutes(90));

            // Submit changes
            await context.SaveChangesAsync();
        });

        // Read the board
        var board = await service.GetBoardAsync(GradedSlug);

        // The advanced competition, second in the taxonomy's order
        var advanced = board.Competitions[1];

        // Dan not among the advanced competition's students
        Assert.DoesNotContain(_danId, advanced.Entrants.Select(entrant => entrant.User.Id));

        // Nor among the advanced competition's grades
        Assert.DoesNotContain(_danId, advanced.Grades.Select(summary => summary.UserId));

        // Still graded in the elementary competition, where he spoke
        Assert.Contains(_danId, board.Competitions[0].Entrants.Select(entrant => entrant.User.Id));
    });

    /// <summary>
    /// A change lands as the grade even where the version it builds on is stamped later than the clock now reads,
    /// as it is once the clock has stepped back, since the newest stamp is what makes a version the grade.
    /// </summary>
    [Fact]
    public Task A_change_lands_even_after_the_clock_stepped_back() => RunTestAsync(async service =>
    {
        // A version stamped an hour ahead of the clock
        await QueryAsync(async context =>
        {
            // The version
            context.HostedGrades.Add(new HostedGrade
            {
                EntryId = _aliceEntryId,
                ProblemId = _advancedFirstId,
                Mark = 3,
                Help = 0,
                InternalComment = string.Empty,
                IsFinal = false,
                AuthorId = _otherGraderId,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(1).TruncateToMicroseconds(),
            });

            // Submit changes
            await context.SaveChangesAsync();
        });

        // A change of the mark
        var grade = await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(5));

        // Handed back as the grade, by the grader who made it
        Assert.Equal((5, _graderId), (grade?.Mark, grade?.UpdatedBy.Id));
    });

    /// <summary>
    /// A change waits while another holds the entry, and then builds on the grade the other left rather than on
    /// the one it would have read before. Two changes run side by side would mostly pass without the lock, so the
    /// other change is held open by hand until this one is seen queued behind it.
    /// </summary>
    [Fact]
    public Task A_change_waiting_on_the_entry_builds_on_the_one_ahead_of_it() => RunTestAsync(async service =>
    {
        // Another grader's change, held open on Alice's entry while a comment arrives
        await QueryAsync(async context =>
        {
            // Another grader in the middle of a change
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Holding Alice's entry
            await context.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM hosted_entries WHERE id = {_aliceEntryId} FOR UPDATE");

            // A comment sent meanwhile, left waiting on the entry
            var waiting = service.UpdateGradeAsync(
                _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(InternalComment: "Late."));

            // Wait until the comment is queued behind the held entry
            await WaitForLockWaiterAsync();

            // The other grader's mark
            context.HostedGrades.Add(new HostedGrade
            {
                EntryId = _aliceEntryId,
                ProblemId = _advancedFirstId,
                Mark = 4,
                Help = 0,
                InternalComment = string.Empty,
                IsFinal = false,
                AuthorId = _otherGraderId,
                CreatedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds(),
            });

            // Written inside the held change
            await context.SaveChangesAsync();

            // The other change finished, letting the comment through
            await transaction.CommitAsync();

            // The comment, once let through
            var grade = await waiting;

            // Handed back
            Assert.NotNull(grade);

            // Carrying the mark the comment waited behind
            Assert.Equal(4, grade.Mark);

            // Carrying the comment too
            Assert.Equal("Late.", grade.InternalComment);
        });
    });

    /// <summary>
    /// Making a problem final settles the marked grade of each student listed on it, as it stands and by the grader
    /// who made it final, and hands back every listed student's grade on the problem. A grade on another problem
    /// stays as it was.
    /// </summary>
    [Fact]
    public Task Making_a_problem_final_settles_each_listed_marked_grade_on_it() => RunTestAsync(async service =>
    {
        // A mark and a comment for Alice's first problem
        await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(4), 1, "Neat."));

        // A mark for Bob's second
        await service.UpdateGradeAsync(_graderId, _advancedSecondId, _bobId, WithMark(3));

        // The first problem made final by another grader, both students listed
        var grades = await service.FinalizeGradesAsync(_otherGraderId, _advancedFirstId, [_aliceId, _bobId]);

        // Handed back for Alice alone, Bob holding nothing on the problem
        var alice = Assert.Single(grades);

        // Named by her
        Assert.Equal(_aliceId, alice.UserId);

        // Final
        Assert.True(alice.Grade.IsFinal);

        // Otherwise as it stood
        Assert.Equal((4, 1, "Neat."), (alice.Grade.Mark, alice.Grade.Help, alice.Grade.InternalComment));

        // By the grader who made it final
        Assert.Equal(_otherGraderId, alice.Grade.UpdatedBy.Id);

        // The graded group's board, read after
        var board = await service.GetBoardAsync(GradedSlug);

        // Bob's second problem still not final
        Assert.False(GradeOf(board, _bobId, _advancedSecondId).Grade?.IsFinal);
    });

    /// <summary>
    /// Making a problem final writes no version for a grade without a mark, for a student not listed, or for a grade
    /// already final, so pressing it twice does not pad the history.
    /// </summary>
    [Fact]
    public Task Making_a_problem_final_skips_unmarked_unlisted_and_final_grades() => RunTestAsync(async service =>
    {
        // Only a comment for Alice's first problem
        await service.UpdateGradeAsync(
            _graderId, _advancedFirstId, _aliceId, new UpdateGradeRequest(InternalComment: "Look again."));

        // The problem made final with her listed
        var unmarked = await service.FinalizeGradesAsync(_graderId, _advancedFirstId, [_aliceId]);

        // Her grade handed back still not final
        Assert.False(Assert.Single(unmarked).Grade.IsFinal);

        // Then a mark for it
        await service.UpdateGradeAsync(_graderId, _advancedFirstId, _aliceId, WithMark(4));

        // The problem made final with only Bob listed
        var unlisted = await service.FinalizeGradesAsync(_graderId, _advancedFirstId, [_bobId]);

        // Nothing handed back, Bob holding nothing on the problem
        Assert.Empty(unlisted);

        // Her comment and her mark, two versions and no more
        Assert.Equal(2, await CountGradeRowsAsync());

        // The problem made final with her listed
        await service.FinalizeGradesAsync(_graderId, _advancedFirstId, [_aliceId]);

        // And again by another grader
        var again = await service.FinalizeGradesAsync(_otherGraderId, _advancedFirstId, [_aliceId]);

        // One version more, from the first time alone
        Assert.Equal(3, await CountGradeRowsAsync());

        // Still the first grader's
        Assert.Equal(_graderId, Assert.Single(again).Grade.UpdatedBy.Id);
    });

    /// <summary>
    /// Making a problem final leaves the grade of a student whose notes are still open as it stands, settling the
    /// rest, and takes it once those notes close, the grace counted from the hand-in.
    /// </summary>
    [Fact]
    public Task Making_a_problem_final_skips_grades_whose_notes_are_still_open() => RunTestAsync(async service =>
    {
        // A mark for Bob's second problem, his clock long run out
        await service.UpdateGradeAsync(_graderId, _advancedSecondId, _bobId, WithMark(3));

        // Alice handed in a minute short of the grace ago
        await MoveAlicesHandInAsync(NoteGraceMinutes - 1);

        // A mark for her on the same problem
        await QueryAsync(async context =>
        {
            // The version
            context.HostedGrades.Add(NewGrade(
                _aliceEntryId, _advancedSecondId, _graderId, mark: 2, help: 0, isFinal: false,
                DateTimeOffset.UtcNow.TruncateToMicroseconds()));

            // Submit changes
            await context.SaveChangesAsync();
        });

        // The problem made final with both listed
        var grades = await service.FinalizeGradesAsync(_graderId, _advancedSecondId, [_aliceId, _bobId]);

        // Bob's settled, Alice's still not
        Assert.Equal(
            [(_aliceId, false), (_bobId, true)],
            grades.OrderBy(grade => grade.UserId == _bobId).Select(grade => (grade.UserId, grade.Grade.IsFinal)));

        // Alice handed in a minute past the grace ago
        await MoveAlicesHandInAsync(NoteGraceMinutes + 1);

        // The problem made final again
        var again = await service.FinalizeGradesAsync(_graderId, _advancedSecondId, [_aliceId]);

        // Her grade now settled
        Assert.True(Assert.Single(again).Grade.IsFinal);
    });

    /// <summary>
    /// Making a problem final lands even where the version it builds on is stamped later than the clock now reads,
    /// as it is once the clock has stepped back, since the newest stamp is what makes a version the grade.
    /// </summary>
    [Fact]
    public Task Making_a_problem_final_lands_even_after_the_clock_stepped_back() => RunTestAsync(async service =>
    {
        // A mark stamped an hour ahead of the clock
        await QueryAsync(async context =>
        {
            // The version
            context.HostedGrades.Add(new HostedGrade
            {
                EntryId = _aliceEntryId,
                ProblemId = _advancedFirstId,
                Mark = 3,
                Help = 0,
                InternalComment = string.Empty,
                IsFinal = false,
                AuthorId = _otherGraderId,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(1).TruncateToMicroseconds(),
            });

            // Submit changes
            await context.SaveChangesAsync();
        });

        // The problem made final
        var grades = await service.FinalizeGradesAsync(_graderId, _advancedFirstId, [_aliceId]);

        // Alice's grade, handed back
        var grade = Assert.Single(grades).Grade;

        // Final, by the grader who made it so
        Assert.Equal((true, _graderId), (grade.IsFinal, grade.UpdatedBy.Id));
    });

    /// <summary>
    /// Making a problem final waits while a change holds one of the entries, and then settles the grade the change
    /// left rather than the one it would have read before.
    /// </summary>
    [Fact]
    public Task Making_a_problem_final_waits_on_a_change_to_one_of_its_entries() => RunTestAsync(async service =>
    {
        // Another grader's change, held open on Alice's entry while the problem is made final
        await QueryAsync(async context =>
        {
            // Another grader in the middle of a change
            await using var transaction = await context.Database.BeginTransactionAsync();

            // Holding Alice's entry
            await context.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM hosted_entries WHERE id = {_aliceEntryId} FOR UPDATE");

            // The problem made final meanwhile, left waiting on the entry
            var waiting = service.FinalizeGradesAsync(_graderId, _advancedFirstId, [_aliceId]);

            // Wait until it is queued behind the held entry
            await WaitForLockWaiterAsync();

            // The other grader's mark and comment
            context.HostedGrades.Add(new HostedGrade
            {
                EntryId = _aliceEntryId,
                ProblemId = _advancedFirstId,
                Mark = 4,
                Help = 0,
                InternalComment = "Late.",
                IsFinal = false,
                AuthorId = _otherGraderId,
                CreatedAt = DateTimeOffset.UtcNow.TruncateToMicroseconds(),
            });

            // Written inside the held change
            await context.SaveChangesAsync();

            // The other change finished, letting the problem be made final
            await transaction.CommitAsync();

            // Alice's grade, once let through
            var grade = Assert.Single(await waiting).Grade;

            // The mark the other grader gave, made final
            Assert.Equal((4, true), (grade.Mark, grade.IsFinal));

            // Their comment kept
            Assert.Equal("Late.", grade.InternalComment);
        });
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // Alice, from Slovakia, in her third year of high school when the graded group opened
        var alice = NewUser(_aliceId, "Alice");
        alice.CountryCode = "SK";
        alice.GraduationYear = 2028;

        // The graders and the students
        context.Users.AddRange(
            NewUser(_graderId, "Grader"),
            NewUser(_otherGraderId, "OtherGrader"),
            alice,
            NewUser(_bobId, "Bob"),
            NewUser(_carolId, "Carol"),
            NewUser(_preparerId, "Preparer"),
            NewUser(_danId, "Dan"),
            NewUser(_strangerId, "Stranger"));

        // The preparer on the MathComps organization's list from the day before every clock started
        SelectionSeed.NewMember(context, "preparer@example.com", _startedAt.AddDays(-1));

        // The one season every round sits in
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // The graded group, closed
        var graded = NewGroup(context, GradedSlug, _startedAt.AddDays(-5), _closesAt);

        // Its elementary round, placed first
        NewRound(context, season, graded, _elementaryRoundId, "mathcomps-elementary-september",
            _elementaryFirstId, _elementarySecondId);

        // Its advanced round
        NewRound(context, season, graded, _advancedRoundId, "mathcomps-advanced-september",
            _advancedFirstId, _advancedSecondId);

        // The practice group, which never closes
        var practice = NewGroup(context, PracticeSlug, _startedAt.AddDays(-5), closesAt: null);

        // The practice round's id
        var practiceRoundId = Guid.CreateVersion7();

        // That round, holding the one problem
        NewRound(context, season, practice, practiceRoundId, "mathcomps-practice", _practiceProblemId);

        // Alice handed in an hour into her clock
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _aliceEntryId,
            UserId = _aliceId,
            RoundId = _advancedRoundId,
            StartedAt = _startedAt,
            FinishedAt = _startedAt.AddMinutes(60),
        });

        // Her first conversation inside it
        NewConversation(context, _aliceFirstSessionId, _aliceId, _advancedFirstId, _startedAt.AddMinutes(10));

        // Her second conversation inside it
        NewConversation(context, _aliceSecondSessionId, _aliceId, _advancedFirstId, _startedAt.AddMinutes(30));

        // What she said about her solution to the first problem
        context.ProblemSelfAssessments.Add(new ProblemSelfAssessment
        {
            UserId = _aliceId,
            ProblemId = _advancedFirstId,
            Comment = "The second case is complete.",
            CreatedAt = _startedAt.AddMinutes(40),
            UpdatedAt = _startedAt.AddMinutes(55),
        });

        // A conversation she started after handing in
        NewConversation(context, _aliceLateSessionId, _aliceId, _advancedFirstId, _startedAt.AddMinutes(90));

        // Her practice on the other problem after the close
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _advancedSecondId, _closesAt.AddDays(1));

        // Bob ran the whole clock
        context.HostedEntries.Add(NewEntry(_bobId, _advancedRoundId, _startedAt));

        // A conversation of his just inside the clock
        NewConversation(context, Guid.CreateVersion7(), _bobId, _advancedSecondId, _startedAt.AddMinutes(170));

        // And one of his just past it
        NewConversation(context, Guid.CreateVersion7(), _bobId, _advancedSecondId, _startedAt.AddMinutes(200));

        // Carol gave her entry up to read the problems
        context.HostedEntries.Add(new HostedEntry
        {
            UserId = _carolId,
            RoundId = _advancedRoundId,
            ForfeitedAt = _startedAt,
        });

        // Carol argued one of them anyway
        NewConversation(context, Guid.CreateVersion7(), _carolId, _advancedFirstId, _startedAt.AddMinutes(5));

        // The preparer sat the advanced round, which makes it a preparer's run
        context.HostedEntries.Add(NewEntry(_preparerId, _advancedRoundId, _startedAt));

        // Arguing a problem inside the clock
        NewConversation(context, Guid.CreateVersion7(), _preparerId, _advancedFirstId, _startedAt.AddMinutes(5));

        // Dan sat the elementary round
        context.HostedEntries.Add(NewEntry(_danId, _elementaryRoundId, _startedAt));

        // Arguing its first problem inside the clock
        NewConversation(context, Guid.CreateVersion7(), _danId, _elementaryFirstId, _startedAt.AddMinutes(20));

        // Dan sat the practice round too
        context.HostedEntries.Add(NewEntry(_danId, practiceRoundId, _startedAt));

        // Arguing its problem
        NewConversation(context, Guid.CreateVersion7(), _danId, _practiceProblemId, _startedAt.AddMinutes(20));

        // The stranger practised once the group had closed
        NewConversation(context, Guid.CreateVersion7(), _strangerId, _advancedFirstId, _closesAt.AddDays(1));

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Finds one entrant's grade on one problem on a board.
    /// </summary>
    /// <param name="board">The board to read.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="problemId">The problem.</param>
    /// <returns>The grade as the board lists it.</returns>
    private static GradeSummaryDto GradeOf(GradingBoardDto board, Guid userId, Guid problemId) =>
        board.Competitions
            .SelectMany(competition => competition.Grades)
            .Single(summary => summary.UserId == userId && summary.ProblemId == problemId);

    /// <summary>
    /// Reads one student's conversations on one problem, with how they are graded on it.
    /// </summary>
    /// <param name="userId">The student.</param>
    /// <param name="problemId">The problem.</param>
    /// <returns>The conversations and their grading.</returns>
    private async Task<AuthorConversationsDto> ReadConversationsAsync(Guid userId, Guid problemId)
    {
        // A fresh scope over the same database
        await using var provider = CreateServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        // The review service, which lists a student's conversations
        var review = scope.ServiceProvider.GetRequiredService<IAdminDefenseReviewService>();

        // The student's conversations on the problem, as the grader reads them
        return await review.GetStudentConversationsAsync(_graderId, userId, new ProblemTarget(problemId));
    }

    /// <summary>
    /// Moves Alice's entry so that she handed in some minutes ago, an hour into her clock as seeded, and moves every
    /// conversation of hers along with it, so those inside the entry still count.
    /// </summary>
    /// <param name="minutesAgo">How long ago she handed in.</param>
    /// <returns>A task that completes once her entry and conversations sit there.</returns>
    private Task MoveAlicesHandInAsync(int minutesAgo) => QueryAsync(async context =>
    {
        // Her entry as it stands now
        var entry = await context.HostedEntries.SingleAsync(candidate => candidate.Id == _aliceEntryId);

        // How far her hand-in moves
        var shift = DateTimeOffset.UtcNow.AddMinutes(-minutesAgo).TruncateToMicroseconds() - entry.FinishedAt!.Value;

        // Both stamps move together, so the hand-in stays an hour into the clock
        entry.StartedAt = entry.StartedAt?.Add(shift);
        entry.FinishedAt = entry.FinishedAt?.Add(shift);

        // Every conversation of hers moves the same way
        await context.DefenseSessions
            .Where(session => session.UserId == _aliceId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                session => session.CreatedAt, session => session.CreatedAt + shift));

        // Where the entry now sits
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// A change setting the mark or taking it back, and nothing else.
    /// </summary>
    /// <param name="mark">The mark, or null to take it back.</param>
    /// <returns>The change.</returns>
    private static UpdateGradeRequest WithMark(int? mark) => new(new GradeMarkChange(mark));

    /// <summary>
    /// Counts every version of every grade written so far.
    /// </summary>
    /// <returns>The count.</returns>
    private Task<int> CountGradeRowsAsync() => QueryValueAsync(context => context.HostedGrades.CountAsync());

    /// <summary>
    /// Waits until some connection to this test's database is queued behind a lock.
    /// </summary>
    private async Task WaitForLockWaiterAsync()
    {
        // Asked often, for a few seconds at most
        for (var attempt = 0; attempt < 200; attempt += 1)
        {
            // How many connections to this database are waiting on a lock right now
            var waiters = await QueryValueAsync(context => context.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT count(*)::int AS "Value" FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock'
                    """)
                .SingleAsync());

            // One is what the test was waiting for
            if (waiters > 0)
                return;

            // Otherwise give it a moment
            await Task.Delay(25);
        }

        // Nothing ever queued, which is what a change taking no lock looks like
        throw new TimeoutException("No change ever waited on the entry.");
    }
}

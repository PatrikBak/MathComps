using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using MathComps.Shared.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;

namespace MathComps.Infrastructure.Tests.Admin;

/// <summary>
/// Integration tests for <see cref="AdminSolutionService"/> against a real PostgreSQL database: what of a graded
/// group is exported to be graded, that nothing the graders write reaches it, and how far each solution has got.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class AdminSolutionServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IAdminSolutionService>(fixture)
{
    /// <summary>
    /// What addresses the graded group.
    /// </summary>
    private const string GradedSlug = "mc-graded";

    /// <summary>
    /// When every finished clock started.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The grader writing everything the export must not carry.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// A student who handed in an hour into the clock.
    /// </summary>
    private readonly Guid _aliceId = Guid.CreateVersion7();

    /// <summary>
    /// A student who ran the whole clock.
    /// </summary>
    private readonly Guid _bobId = Guid.CreateVersion7();

    /// <summary>
    /// A student whose clock is still running.
    /// </summary>
    private readonly Guid _carolId = Guid.CreateVersion7();

    /// <summary>
    /// Somebody already preparing the competitions when they sat the round.
    /// </summary>
    private readonly Guid _preparerId = Guid.CreateVersion7();

    /// <summary>
    /// A student who started their clock and said nothing.
    /// </summary>
    private readonly Guid _daveId = Guid.CreateVersion7();

    /// <summary>
    /// The round's first problem.
    /// </summary>
    private readonly Guid _firstId = Guid.CreateVersion7();

    /// <summary>
    /// The round's second problem.
    /// </summary>
    private readonly Guid _secondId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's entry.
    /// </summary>
    private readonly Guid _aliceEntryId = Guid.CreateVersion7();

    /// <summary>
    /// Bob's entry.
    /// </summary>
    private readonly Guid _bobEntryId = Guid.CreateVersion7();

    /// <summary>
    /// Carol's entry.
    /// </summary>
    private readonly Guid _carolEntryId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's second conversation about the first problem, the first one inside her entry.
    /// </summary>
    private readonly Guid _aliceSessionId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The service under test with what it reads through
        services.AddAdminSolutions();

        // The grading dialog's reader, whose numbering the export has to match, with what it reads through
        services.AddPaginationOptions();
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();
        services.AddScoped<IAdminDefenseReviewService, AdminDefenseReviewService>();
    }

    /// <summary>
    /// The export is what an agent grades from without having seen any grade. Marks, help, the graders' comments,
    /// claims, the conversation about a grade and the notes on a student's conversation change nothing in it but which
    /// solutions read as touched.
    /// </summary>
    [Fact]
    public Task Graders_change_nothing_in_the_export_but_what_reads_as_touched() => RunTestAsync(async service =>
    {
        // The export before any grader has touched the group
        var before = await ExportUntouchedAsync(service);

        // Everything a grader can write
        await WriteGradingAsync();

        // The export again
        var after = await ExportUntouchedAsync(service);

        // Not a character differs
        Assert.Equal(before, after);

        // And the grades did land, or the comparison would prove nothing
        Assert.Contains(
            (await service.ReadStandingsAsync(GradedSlug)).SelectMany(problem => problem.Solutions),
            solution => solution.State == SolutionState.Final);
    });

    /// <summary>
    /// Only finished entries somebody grades are exported, each with the conversations and messages that count. A
    /// conversation keeps the number the grading dialog gives it, which counts the ones that don't count too.
    /// </summary>
    [Fact]
    public Task Only_what_counts_is_exported_under_the_dialogs_numbers() => RunTestAsync(async service =>
    {
        // The first problem, the one everybody spoke about
        var problem = (await service.ReadProblemsAsync(GradedSlug))[0];

        // Not Carol, whose clock runs, nor the preparer, whom nobody grades
        Assert.Equal(["Alice", "Bob"], problem.Solutions.Select(solution => solution.Student));

        // Alice's conversations that count
        var conversations = problem.Solutions[0].Conversations;

        // Her first started before her clock, so the other two stay the second and the third
        Assert.Equal([2, 3], conversations.Select(conversation => conversation.Number));

        // What she sent after handing in is left out
        Assert.Equal([0, 1, 2, 3], conversations[0].Messages.Select(message => message.Number));

        // The page as it was read comes with the message it was sent with
        Assert.Equal(["The page as read"], conversations[0].Messages[2].PhotoTexts);
    });

    /// <summary>
    /// The number the export gives a conversation is its place among those the grading dialog lists.
    /// </summary>
    [Fact]
    public Task A_conversation_goes_by_its_place_in_the_grading_dialog() => RunTestAsync(async service =>
    {
        // Alice's conversations about the first problem as the export has them
        var exported = (await service.ReadProblemsAsync(GradedSlug))[0].Solutions[0].Conversations;

        // The same ones as the dialog lists them to a grader
        var listed = await QueryValueAsync<IAdminDefenseReviewService, AuthorConversationsDto>(
            (_, dialog) => dialog.GetStudentConversationsAsync(_graderId, _aliceId, new ProblemTarget(_firstId)));

        // Each exported one is the conversation the dialog lists under that number
        await QueryAsync(async context =>
        {
            // Every exported conversation
            foreach (var conversation in exported)
            {
                // The conversation its first message belongs to
                var sessionId = await context.DefenseTurns
                    .Where(turn => turn.Id == conversation.Messages[0].TurnId)
                    .Select(turn => turn.SessionId)
                    .SingleAsync();

                // Is the one at that place in the dialog
                Assert.Equal(listed.Conversations[conversation.Number - 1].Id, sessionId);
            }
        });
    });

    /// <summary>
    /// One problem's export as the file it becomes, so a change to what the agents read shows as a diff.
    /// </summary>
    [Fact]
    public Task A_problem_exports_as_its_file() => RunTestAsync(async service =>
    {
        // The first problem's file, the ids differing from run to run
        await Verify((await service.ReadProblemsAsync(GradedSlug))[0].ToJson(), "json")
            .ScrubInlineGuids()
            .UseDirectory("Snapshots");
    });

    /// <summary>
    /// A grader's claim or mark touches the one solution it is on. A comment alone touches none.
    /// </summary>
    [Fact]
    public Task A_claimed_or_marked_solution_is_exported_as_touched() => RunTestAsync(async service =>
    {
        // The grades, the claim and the comment
        await WriteGradingAsync();

        // A claim with no mark, on Alice's solution to the second problem
        await QueryAsync(async context =>
        {
            // The claim
            context.HostedGradeClaims.Add(
                new HostedGradeClaim { EntryId = _aliceEntryId, ProblemId = _secondId, GraderId = _graderId });

            // Save it
            await context.SaveChangesAsync();
        });

        // Both problems as exported
        var problems = await service.ReadProblemsAsync(GradedSlug);

        // Alice and Bob are marked on the first problem
        Assert.Equal([true, true], problems[0].Solutions.Select(solution => solution.Touched));

        // On the second Alice is claimed and Bob has only a comment
        Assert.Equal([true, false], problems[1].Solutions.Select(solution => solution.Touched));
    });

    /// <summary>
    /// A problem carries the scheme of its newest run. A solution carries what the newest run with a suggestion for it
    /// says to tell its student, and nothing of the mark.
    /// </summary>
    [Fact]
    public Task A_graded_problem_carries_its_scheme_and_each_solutions_newest_ideas() => RunTestAsync(async service =>
    {
        // Two runs over the first problem, the second one marking Alice alone
        await QueryAsync(async context =>
        {
            // The older run, with a proposal for Alice and one for Bob
            var older = NewRun("The old scheme.", _startedAt.AddDays(1));
            context.GradeProposals.AddRange(
                NewProposal(older, _aliceEntryId, "Say why."),
                NewProposal(older, _bobEntryId, "Try a table."));

            // The newer run, with a changed scheme
            var newer = NewRun("The new scheme.", _startedAt.AddDays(2));
            context.GradeProposals.Add(NewProposal(newer, _aliceEntryId, "Say why it is odd."));

            // Submit both
            context.PreGradings.AddRange(older, newer);
            await context.SaveChangesAsync();
        });

        // The first problem as exported
        var problem = (await service.ReadProblemsAsync(GradedSlug))[0];

        // The newest scheme, since the run which brought it
        Assert.Equal(new GradeSchemeDto("The new scheme.", _startedAt.AddDays(2)), problem.Scheme);

        // Alice's ideas come from the newer run, Bob's from the older one, the newest to propose anything for him
        Assert.Equal(
            [new SolutionSuggestion("Say why it is odd."), new SolutionSuggestion("Try a table.")],
            problem.Solutions.Select(solution => solution.Suggestion));

        // Nothing else of a proposal is there
        Assert.DoesNotContain("nobody exports", problem.ToJson());
    });

    /// <summary>
    /// A running clock puts a solution in running whatever a grader has written. A finished one is final or marked
    /// by its grade, and finished while it has no mark, a grader's comment or not.
    /// </summary>
    [Fact]
    public Task Each_solution_stands_where_its_clock_and_grade_put_it() => RunTestAsync(async service =>
    {
        // The grades and comments
        await WriteGradingAsync();

        // Where everything stands
        var standings = await service.ReadStandingsAsync(GradedSlug);

        // The first problem: a final grade, an open mark, and a mark on a clock still running
        Assert.Equal(
            [("Alice", SolutionState.Final), ("Bob", SolutionState.Marked), ("Carol", SolutionState.Running)],
            standings[0].Solutions.Select(solution => (solution.Student, solution.State)));

        // The second problem: no grade at all, and a comment with no mark
        Assert.Equal(
            [("Alice", SolutionState.Finished), ("Bob", SolutionState.Finished)],
            standings[1].Solutions.Select(solution => (solution.Student, solution.State)));
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The grader and the students
        context.Users.AddRange(
            NewUser(_graderId, "Grader"),
            NewUser(_aliceId, "Alice"),
            NewUser(_bobId, "Bob"),
            NewUser(_carolId, "Carol"),
            NewUser(_preparerId, "Preparer"),
            NewUser(_daveId, "Dave"));

        // The preparer on the MathComps organization's list from the day before every clock started
        SelectionSeed.NewMember(context, "preparer@example.com", _startedAt.AddDays(-1));

        // The one season the round sits in
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", sortOrder: 100);

        // The graded group with its one round of two problems
        var group = NewGroup(context, GradedSlug, _startedAt.AddDays(-5), _startedAt.AddDays(5));
        var roundId = Guid.CreateVersion7();
        NewRound(context, season, group, roundId, "mathcomps-elementary-september", _firstId, _secondId);

        // The first problem's texts: written in Slovak, translated, with a note for marking
        context.ProblemTexts.AddRange(
            NewText(DocumentType.Statement, Language.SK, "Zadanie", isOriginal: true),
            NewText(DocumentType.Statement, Language.EN, "Statement", isOriginal: false),
            NewText(DocumentType.Solution, Language.SK, "Riešenie", isOriginal: true),
            NewText(DocumentType.GradingNote, Language.EN, "- Needs none: parity", isOriginal: true));

        // Alice handed in an hour into her clock
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _aliceEntryId,
            UserId = _aliceId,
            RoundId = roundId,
            StartedAt = _startedAt,
            FinishedAt = _startedAt.AddMinutes(60),
        });

        // A conversation of hers from before her clock started, which doesn't count
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _firstId, _startedAt.AddMinutes(-30));

        // Her next one, inside the entry
        NewConversation(context, _aliceSessionId, _aliceId, _firstId, _startedAt.AddMinutes(10));

        // Mathilda's answer in it
        NewTurn(context, _aliceSessionId, sequence: 1, TranscriptRole.Examiner, _startedAt.AddMinutes(11))
            .Content = "Why is it odd?";

        // Alice's reply, sent with a photo whose text she then edited
        var reply = NewTurn(context, _aliceSessionId, sequence: 2, TranscriptRole.Candidate, _startedAt.AddMinutes(20));
        reply.Content = "The page, corrected";
        var photo = DefenseSeed.NewPhoto(_aliceId, drawings: 1);
        photo.Position = 0;
        reply.Photos.Add(photo);

        // She asks for a hint with the button
        var hint = NewTurn(context, _aliceSessionId, sequence: 3, TranscriptRole.Candidate, _startedAt.AddMinutes(25));
        hint.Content = "A hint, please";
        hint.IsHintClick = true;

        // A message after she handed in
        NewTurn(context, _aliceSessionId, sequence: 4, TranscriptRole.Candidate, _startedAt.AddMinutes(70))
            .Content = "Too late";

        // Her third conversation, still inside the entry
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _firstId, _startedAt.AddMinutes(30));

        // And one about the second problem
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _secondId, _startedAt.AddMinutes(40));

        // Bob ran the whole clock and spoke about both problems
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _bobEntryId,
            UserId = _bobId,
            RoundId = roundId,
            StartedAt = _startedAt,
        });
        NewConversation(context, Guid.CreateVersion7(), _bobId, _firstId, _startedAt.AddMinutes(20));
        NewConversation(context, Guid.CreateVersion7(), _bobId, _secondId, _startedAt.AddMinutes(50));

        // Carol started ten minutes ago and is speaking now
        var justNow = DateTimeOffset.UtcNow.TruncateToMicroseconds().AddMinutes(-10);
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _carolEntryId,
            UserId = _carolId,
            RoundId = roundId,
            StartedAt = justNow,
        });
        NewConversation(context, Guid.CreateVersion7(), _carolId, _firstId, justNow.AddMinutes(1));

        // Dave started their clock and never spoke
        context.HostedEntries.Add(NewEntry(_daveId, roundId, _startedAt));

        // What Alice wrote about her solution of the first problem, and Bob about his of the second
        context.ProblemSelfAssessments.AddRange(
            NewSelfAssessment(_aliceId, _firstId, "The last step is shaky"),
            NewSelfAssessment(_bobId, _secondId, "I ran out of time"));

        // The preparer sat the round, which makes it a preparer's run
        context.HostedEntries.Add(NewEntry(_preparerId, roundId, _startedAt));
        NewConversation(context, Guid.CreateVersion7(), _preparerId, _firstId, _startedAt.AddMinutes(5));

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Builds one text of the first problem.
    /// </summary>
    /// <param name="type"><inheritdoc cref="ProblemText.DocumentType" path="/summary"/></param>
    /// <param name="language"><inheritdoc cref="ProblemText.Language" path="/summary"/></param>
    /// <param name="markdown"><inheritdoc cref="ProblemText.MarkdownText" path="/summary"/></param>
    /// <param name="isOriginal"><inheritdoc cref="ProblemText.IsOriginal" path="/summary"/></param>
    /// <returns>The text.</returns>
    private ProblemText NewText(DocumentType type, Language language, string markdown, bool isOriginal) => new()
    {
        ProblemId = _firstId,
        DocumentType = type,
        Language = language,
        MarkdownText = markdown,
        IsOriginal = isOriginal,
        DateModified = _startedAt.UtcDateTime,
    };

    /// <summary>
    /// Builds what a student wrote about their own solution of one problem.
    /// </summary>
    /// <param name="userId"><inheritdoc cref="ProblemSelfAssessment.UserId" path="/summary"/></param>
    /// <param name="problemId"><inheritdoc cref="ProblemSelfAssessment.ProblemId" path="/summary"/></param>
    /// <param name="comment"><inheritdoc cref="ProblemSelfAssessment.Comment" path="/summary"/></param>
    /// <returns>The self-assessment.</returns>
    private static ProblemSelfAssessment NewSelfAssessment(Guid userId, Guid problemId, string comment) => new()
    {
        UserId = userId,
        ProblemId = problemId,
        Comment = comment,
        CreatedAt = _startedAt,
        UpdatedAt = _startedAt,
    };

    /// <summary>
    /// Writes one of everything a grader writes: a final grade, open ones with and without a mark, a mark on a
    /// running entry, a claim, a message to a student and notes on a conversation.
    /// </summary>
    /// <returns>A task that completes once it is all saved.</returns>
    private Task WriteGradingAsync() => QueryAsync(async context =>
    {
        // When the graders wrote
        var writtenAt = _startedAt.AddDays(1);

        // A final grade with help
        var final = NewGrade(_aliceEntryId, _firstId, _graderId, mark: 6, help: 1, isFinal: true, writtenAt);
        final.InternalComment = "Clean parity argument";

        // An open mark
        var open = NewGrade(_bobEntryId, _firstId, _graderId, mark: 3, help: 0, isFinal: false, writtenAt);

        // A comment with no mark yet
        var unmarked = NewGrade(_bobEntryId, _secondId, _graderId, mark: 0, help: 0, isFinal: false, writtenAt);
        unmarked.Mark = null;
        unmarked.InternalComment = "Come back to this one";

        // A mark on an entry still running
        var early = NewGrade(_carolEntryId, _firstId, _graderId, mark: 2, help: 0, isFinal: false, writtenAt);

        // All the grades
        context.HostedGrades.AddRange(final, open, unmarked, early);

        // A grader holding the open one
        context.HostedGradeClaims.Add(
            new HostedGradeClaim { EntryId = _bobEntryId, ProblemId = _firstId, GraderId = _graderId });

        // A message to the student about their grade
        NewMessage(context, _aliceEntryId, _firstId, _graderId, writtenAt);

        // A note on the student's conversation
        context.AdminNotes.Add(new AdminNote
        {
            AuthorId = _graderId,
            SessionId = _aliceSessionId,
            TurnId = null,
            Content = "She should not have asked that",
            Category = null,
            ResolvedAt = null,
            CreatedAt = writtenAt,
            UpdatedAt = writtenAt,
        });

        // Mathilda's reply in that conversation
        var replyId = await context.DefenseTurns
            .Where(turn => turn.SessionId == _aliceSessionId && turn.Role == TranscriptRole.Examiner)
            .Select(turn => turn.Id)
            .SingleAsync();

        // A note pinned to that one reply
        context.AdminNotes.Add(new AdminNote
        {
            AuthorId = _graderId,
            SessionId = _aliceSessionId,
            TurnId = replyId,
            Content = "This question gave it away",
            Category = null,
            ResolvedAt = null,
            CreatedAt = writtenAt,
            UpdatedAt = writtenAt,
        });

        // Save it all
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Builds one grading run of the first problem.
    /// </summary>
    /// <param name="scheme"><inheritdoc cref="PreGrading.Scheme" path="/summary"/></param>
    /// <param name="finishedAt"><inheritdoc cref="PreGrading.FinishedAt" path="/summary"/></param>
    /// <returns>The run.</returns>
    private PreGrading NewRun(string scheme, DateTimeOffset finishedAt) => new()
    {
        ProblemId = _firstId,
        Scheme = scheme,
        GitCommit = new string('a', 40),
        FinishedAt = finishedAt,
    };

    /// <summary>
    /// Builds what a run proposes for one solution.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="entryId">The solution's entry.</param>
    /// <param name="ideas">What to tell the student.</param>
    /// <returns>The proposal.</returns>
    private static GradeProposal NewProposal(PreGrading run, Guid entryId, string ideas) => new()
    {
        PreGradingId = run.Id,
        EntryId = entryId,
        Summary = "A summary nobody exports.",
        NeedsDecision = "A decision nobody exports.",
        FeedbackIdeas = ideas,
    };

    /// <summary>
    /// Reads the group's export as the files hold it, with every solution marked untouched.
    /// </summary>
    /// <param name="service">The service under test.</param>
    /// <returns>Every problem's JSON.</returns>
    private static async Task<string> ExportUntouchedAsync(IAdminSolutionService service) =>
        // Each problem as its file is written, every solution as if nobody had been there
        string.Join('\n', (await service.ReadProblemsAsync(GradedSlug)).Select(problem => (problem with
        {
            Solutions = [.. problem.Solutions.Select(solution => solution with { Touched = false })],
        }).ToJson()));
}

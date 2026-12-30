using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Admin;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// A made-up run on one problem. Anna has no suggestion yet, Boris has one no grader touched, and Cecil's is kept.
/// The keeper of the scheme changed it on Anna's request, so Anna was marked twice.
/// </summary>
internal static class DemoRun
{
    /// <summary>
    /// The demo problem's slug.
    /// </summary>
    public const string Slug = "76-mathcomps-demo-1";

    /// <summary>
    /// The scheme the problem stands under before the run.
    /// </summary>
    public const string Started = "1 for the answer";

    /// <summary>
    /// What the scheme's keeper changes the starting scheme to.
    /// </summary>
    public const string Changed = "1 for the answer, 3 for trying the smaller ones";

    /// <summary>
    /// The commit the run worked from.
    /// </summary>
    public static readonly string Commit = new('a', 40);

    /// <summary>
    /// The entry whose solution is new to the AI.
    /// </summary>
    public static readonly Guid Anna = Guid.Parse("01a30000-0000-7000-8000-0000aaaaaaaa");

    /// <summary>
    /// The entry with a suggestion no grader touched, of a student whose account is gone.
    /// </summary>
    public static readonly Guid Boris = Guid.Parse("01a30000-0000-7000-8000-0000bbbbbbbb");

    /// <summary>
    /// The entry whose suggestion a grader touched.
    /// </summary>
    private static readonly Guid _cecil = Guid.Parse("01a30000-0000-7000-8000-0000cccccccc");

    /// <summary>
    /// The problem as the export writes it.
    /// </summary>
    public static ProblemSolutions Problem { get; } = new(
        Guid.Empty,
        Slug,
        [
            new ProblemDocument(DocumentType.Statement, Language.SK, IsOriginal: true, "Nájdite najmenšie $n$."),
            new ProblemDocument(DocumentType.Statement, Language.EN, IsOriginal: false, "Find the smallest $n$."),
            new ProblemDocument(DocumentType.Solution, Language.CS, IsOriginal: false, "Je to pět."),
            new ProblemDocument(DocumentType.Solution, Language.SK, IsOriginal: true, "Je to $5$."),
            new ProblemDocument(DocumentType.Hints, Language.SK, IsOriginal: true, "Skúste malé $n$."),
            new ProblemDocument(DocumentType.GradingNote, Language.EN, IsOriginal: true, "A table needs no reason."),
        ],
        [
            new StudentSolution(
                Anna,
                "anna",
                "I had help from a friend.",
                [
                    new SolutionConversation(
                        Number: 1,
                        [
                            Message(number: 0, TranscriptRole.Examiner, "Tell me."),
                            Message(number: 1, TranscriptRole.Candidate, "It is 5."),
                            Message(number: 2, TranscriptRole.Examiner, "Why?"),
                            Message(number: 3, TranscriptRole.Candidate, "Smaller ones fail."),
                        ]),
                ],
                Touched: false,
                Suggestion: null),
            new StudentSolution(
                Boris,
                Student: null,
                SelfAssessment: null,
                // The first conversation didn't count, so the numbers start at 2
                [
                    new SolutionConversation(
                        Number: 2,
                        [
                            Message(number: 0, TranscriptRole.Examiner, "Tell me."),
                            Message(number: 1, TranscriptRole.Candidate, "No idea."),
                        ]),
                ],
                Touched: false,
                new SolutionSuggestion("Start with small numbers.")),
            new StudentSolution(
                _cecil,
                "cecil",
                SelfAssessment: null,
                [new SolutionConversation(Number: 1, [Message(number: 1, TranscriptRole.Candidate, "Seven.")])],
                Touched: true,
                new SolutionSuggestion(FeedbackIdeas: null)),
        ],
        new GradeSchemeDto(Started, DateTimeOffset.UnixEpoch));

    /// <summary>
    /// What the workflow returns about the run.
    /// </summary>
    public static object Summary => new
    {
        gitCommit = Commit,
        problems = new[] { Entry },
        failed = Array.Empty<string>(),
    };

    /// <summary>
    /// What the summary says about the problem.
    /// </summary>
    public static PreGradedEntry Entry => new(
        Slug,
        Scheme: "scheme-at-the-start",
        Writer: null,
        new Dictionary<string, string[]>
        {
            ["aaaaaaaa"] = ["grade demo aaaaaaaa", "regrade demo aaaaaaaa"],
            ["bbbbbbbb"] = ["grade demo bbbbbbbb"],
        },
        Ruling: "keeper demo",
        new Dictionary<string, string>
        {
            ["aaaaaaaa"] = "feedback aaaaaaaa",
            ["bbbbbbbb"] = "feedback bbbbbbbb",
        },
        Remarks: ["mathilda demo 1"]);

    /// <summary>
    /// What every agent of the run answered, to change as a test needs.
    /// </summary>
    public static Dictionary<string, object> Answers => new()
    {
        ["grade demo aaaaaaaa"] = new
        {
            proposal = Proposal(own: 1, helped: 0),
            request = new { kind = "Wrong", schemeMark = 1, why = "A route is missing" },
        },
        ["grade demo bbbbbbbb"] = new
        {
            proposal = Proposal(own: 0, helped: 1, conversation: 2),
            request = new { kind = "SaysNothing", why = "Nothing on guesses" },
        },
        ["keeper demo"] = new
        {
            answers = new Dictionary<string, string> { ["aaaaaaaa"] = "It is a route", ["bbbbbbbb"] = "It stays" },
            scheme = Changed,
        },
        ["regrade demo aaaaaaaa"] = new
        {
            proposal = Proposal(own: 4, helped: 0),
            request = new { kind = "SaysNothing", why = "Still nothing on tables" },
        },
        ["feedback aaaaaaaa"] = new
        {
            ideas = new Dictionary<string, string[]>
            {
                [Slug] = ["Say why the smaller ones fail.", "Try a table."],
            },
            round = new { problem = Slug, text = "Write the reasons down." },
        },
        ["feedback bbbbbbbb"] = new
        {
            ideas = new Dictionary<string, string[]> { [Slug] = [] },
            round = (object?)null,
        },
        ["mathilda demo 1"] = new
        {
            remarks = new[]
            {
                new
                {
                    solution = "aaaaaaaa",
                    message = new { conversation = 1, message = 2 },
                    category = "Tone",
                    text = "Curt.",
                },
            },
        },
    };

    /// <summary>
    /// A proposal worth the given points, resting on the student's first message.
    /// </summary>
    /// <param name="own">The points the student earned on their own.</param>
    /// <param name="helped">The points the examiner's help brought.</param>
    /// <param name="conversation">The conversation the message is in.</param>
    /// <returns>The proposal as a grader answers it.</returns>
    public static object Proposal(int own, int helped, int conversation = 1)
    {
        // The one message everything rests on
        var messages = new[] { new { conversation, message = 1 } };

        // One point entry, or none for nothing earned
        object[] Points(int count) =>
            count == 0 ? [] : [new { points = count, text = "The answer", messages }];

        // The grader's part of a proposal
        return new
        {
            summary = "The student knew the answer.",
            theirWork = Points(own),
            help = Points(helped),
            missing = new[] { new { text = "The proof", messages } },
            needsDecision = (string?)null,
        };
    }

    /// <summary>
    /// One message sent without a photo.
    /// </summary>
    /// <param name="number">The message's number in its conversation.</param>
    /// <param name="role">Who wrote it.</param>
    /// <param name="text">What it says.</param>
    /// <returns>The message.</returns>
    private static SolutionMessage Message(int number, TranscriptRole role, string text) =>
        // No turn behind it, as in a problem read back from a file
        new(number, Guid.Empty, role, text, PhotoTexts: [], Photos: [], Drawings: 0, IsHintClick: false);
}

/// <summary>
/// A problem of the workflow's summary, to change as a test needs.
/// </summary>
/// <param name="Slug">The problem's slug.</param>
/// <param name="Scheme">The name of the scheme's copy; null when the run wrote the scheme.</param>
/// <param name="Writer">Which agent wrote the scheme; null when the problem had one.</param>
/// <param name="Steps">The agents which marked each solution.</param>
/// <param name="Ruling">Which agent answered the requests.</param>
/// <param name="Feedback">Which agent has each solution's feedback.</param>
/// <param name="Remarks">The agents which read the examiner's replies.</param>
internal sealed record PreGradedEntry(
    string Slug,
    string? Scheme,
    string? Writer,
    IReadOnlyDictionary<string, string[]> Steps,
    string? Ruling,
    IReadOnlyDictionary<string, string> Feedback,
    string[] Remarks);

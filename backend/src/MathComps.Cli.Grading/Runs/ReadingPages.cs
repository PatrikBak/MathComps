using System.Text;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Extensions;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// The pages the agents read about a problem and its solutions. A solution goes by its code there, never by its
/// student's name.
/// </summary>
public static class ReadingPages
{
    /// <summary>
    /// What a page says where there is nothing to show.
    /// </summary>
    private const string Nothing = "(none)";

    /// <summary>
    /// Writes the problem as a grader needs it: the statement, the reference solution and the grading note.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The page.</returns>
    public static string Problem(ProblemSolutions problem) =>
        // Each part under its own heading
        Page(
            $"# Problem {problem.Problem}",
            "## Statement",
            PickText(problem, DocumentType.Statement),
            "## Reference solution",
            PickText(problem, DocumentType.Solution),
            "## Grading note",
            PickText(problem, DocumentType.GradingNote));

    /// <summary>
    /// Writes the author's hints, on a page of their own since the examiner had all of them and the student heard only
    /// those she passed on.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The page.</returns>
    public static string Hints(ProblemSolutions problem) =>
        // The hints under their heading
        Page("# Author's hints", PickText(problem, DocumentType.Hints));

    /// <summary>
    /// Writes what has been suggested to tell the student about one solution, so the same advice isn't given again.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <returns>The page.</returns>
    public static string Ideas(StudentSolution solution) =>
        // The ideas under their heading
        Page("# Ideas already suggested for this solution", solution.Suggestion?.FeedbackIdeas ?? Nothing);

    /// <summary>
    /// Writes one student's conversations about one problem, every message under its number and author.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <returns>The page.</returns>
    public static string Solution(StudentSolution solution)
    {
        // The heading names the solution, never the student
        var parts = new List<string> { $"# Solution {SolutionCode.Of(solution.EntryId)}" };

        // Every conversation in the order it was held
        foreach (var conversation in solution.Conversations)
        {
            // The conversation by its number
            parts.Add($"## Conversation {conversation.Number}");

            // Each message under its number and who wrote it
            foreach (var message in conversation.Messages)
            {
                // The message's number and author
                parts.Add($"### Message {message.Number}, {AuthorOf(message.Role)}");

                // The message itself
                parts.Add(message.Text.Trim());

                // What the text leaves out
                parts.AddRange(PhotoNotes(solution, conversation, message));
            }
        }

        // What the student wrote for whoever grades them
        if (solution.SelfAssessment is { } note)
        {
            // A heading for the note
            parts.Add("## The student's note to the grader");

            // The note as the student wrote it
            parts.Add(note.Trim());
        }

        // The whole page
        return Page([.. parts]);
    }

    /// <summary>
    /// Names the images of the pages one message went out with, as they lie beside the solution's page.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <param name="conversation">The message's conversation.</param>
    /// <param name="message">The message.</param>
    /// <returns>Each image's name with the exported file it is a copy of, in page order.</returns>
    public static IReadOnlyList<(string Image, string Photo)> Images(
        StudentSolution solution, SolutionConversation conversation, SolutionMessage message) =>
        // Numbered from the first page of the message
        [.. message.Photos.Select((photo, index) => (
            $"{SolutionCode.Of(solution.EntryId)}-{conversation.Number}-{message.Number}-{index + 1}" +
                Path.GetExtension(photo),
            photo))];

    /// <summary>
    /// Says what a reader of a message's text has to know about the pages sent with it.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <param name="conversation">The message's conversation.</param>
    /// <param name="message">The message.</param>
    /// <returns>A note per thing to know.</returns>
    private static IEnumerable<string> PhotoNotes(
        StudentSolution solution, SolutionConversation conversation, SolutionMessage message)
    {
        // The pages there are to look at
        if (message.Photos.Count > 0)
        {
            // The names of the pages' images
            var images = Images(solution, conversation, message).Select(page => page.Image).ToJoinedString();

            // What the student sent, and how little of it the examiner saw
            yield return $"(Pages photographed with this message: {images}. Mathilda never saw a page. She got the " +
                $"text above, and this many drawings cut out of the pages: {message.Drawings}.)";
        }

        // The pages the export couldn't fetch
        var lost = message.PhotoTexts.Count - message.Photos.Count;

        // A page nobody can look at is still one the student sent
        if (lost > 0)
            yield return $"(Pages photographed with this message which couldn't be fetched: {lost}.)";
    }

    /// <summary>
    /// Picks one text of a problem, in English where there is an English one and in the original language otherwise.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <param name="type">Which text.</param>
    /// <returns>The text, or a note that the problem has none.</returns>
    private static string PickText(ProblemSolutions problem, DocumentType type) =>
        // English first and the original second
        problem.Texts
            .Where(text => text.Type == type)
            .OrderByDescending(text => text.Language == Language.EN)
            .ThenByDescending(text => text.IsOriginal)
            .Select(text => text.Text.Trim())
            .FirstOrDefault() ?? Nothing;

    /// <summary>
    /// Names a side of a conversation as the pages call it.
    /// </summary>
    /// <param name="role">The side.</param>
    /// <returns>Its name.</returns>
    private static string AuthorOf(TranscriptRole role) => role switch
    {
        TranscriptRole.Examiner => "Mathilda",
        TranscriptRole.Candidate => "student",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role."),
    };

    /// <summary>
    /// Joins the parts of a page, a blank line between each two.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The page, ending in a line break.</returns>
    private static string Page(params string[] parts) =>
        // Markdown reads a blank line as the end of a block
        new StringBuilder().AppendJoin("\n\n", parts).Append('\n').ToString();
}

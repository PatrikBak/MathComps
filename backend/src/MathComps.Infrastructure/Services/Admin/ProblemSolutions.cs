using System.Text.Json.Serialization;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Defense;

namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// One problem with its texts and what the students said about it, as it is read by somebody about to grade it. The
/// problem's own id and each message's turn id are for the caller and stay out of its JSON.
/// </summary>
/// <param name="ProblemId"><inheritdoc cref="ProblemText.ProblemId" path="/summary"/></param>
/// <param name="Problem"><inheritdoc cref="Problem.Slug" path="/summary"/></param>
/// <param name="Texts">Every text the problem has.</param>
/// <param name="Solutions">The finished solutions, by username.</param>
/// <param name="Scheme">The marking scheme the problem stands under; null while no grading run has graded it.</param>
public sealed record ProblemSolutions(
    [property: JsonIgnore] Guid ProblemId,
    string Problem,
    IReadOnlyList<ProblemDocument> Texts,
    IReadOnlyList<StudentSolution> Solutions,
    ProblemScheme? Scheme);

/// <summary>
/// A marking scheme of a problem.
/// </summary>
/// <param name="Text"><inheritdoc cref="PreGrading.Scheme" path="/summary"/></param>
/// <param name="Since">When the problem began to stand under this text.</param>
public sealed record ProblemScheme(string Text, DateTimeOffset Since);

/// <summary>
/// One text of a problem.
/// </summary>
/// <param name="Type"><inheritdoc cref="ProblemText.DocumentType" path="/summary"/></param>
/// <param name="Language"><inheritdoc cref="ProblemText.Language" path="/summary"/></param>
/// <param name="IsOriginal"><inheritdoc cref="ProblemText.IsOriginal" path="/summary"/></param>
/// <param name="Text"><inheritdoc cref="ProblemText.MarkdownText" path="/summary"/></param>
public sealed record ProblemDocument(DocumentType Type, Language Language, bool IsOriginal, string Text);

/// <summary>
/// One student's solution of one problem.
/// </summary>
/// <param name="EntryId">The entry the solution is graded under.</param>
/// <param name="Student">The student's username; null when they have none or their account is deleted.</param>
/// <param name="SelfAssessment">
/// What the student wrote about their own solution for whoever grades it; null when they wrote nothing.
/// </param>
/// <param name="Conversations">The conversations that count toward the grade, oldest first.</param>
/// <param name="Touched">Whether a grader has taken the solution's grade or given it a mark.</param>
/// <param name="Suggestion">What the AI suggests for the solution now; null while no run has a proposal for it.</param>
public sealed record StudentSolution(
    Guid EntryId,
    string? Student,
    string? SelfAssessment,
    IReadOnlyList<SolutionConversation> Conversations,
    bool Touched,
    SolutionSuggestion? Suggestion);

/// <summary>
/// The AI's suggestion for a solution, cut down to what to tell the student: no mark and nothing the mark is made of.
/// </summary>
/// <param name="FeedbackIdeas"><inheritdoc cref="GradeProposal.FeedbackIdeas" path="/summary"/></param>
public sealed record SolutionSuggestion(
    // Written even when null, so a suggestion with no ideas still shows the field
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? FeedbackIdeas);

/// <summary>
/// One conversation of a solution.
/// </summary>
/// <param name="Number">
/// The conversation's place among all the student's conversations about the problem (see
/// <see cref="DefenseSessionQueryableExtensions.InNumberOrder"/>), so a number is missing where one doesn't count.
/// </param>
/// <param name="Messages">What was said while the entry counted, in order.</param>
public sealed record SolutionConversation(int Number, IReadOnlyList<SolutionMessage> Messages);

/// <summary>
/// One message of a conversation.
/// </summary>
/// <param name="Number"><inheritdoc cref="DefenseTurn.Sequence" path="/summary"/></param>
/// <param name="TurnId">The turn the message is.</param>
/// <param name="Role"><inheritdoc cref="DefenseTurn.Role" path="/summary"/></param>
/// <param name="Text"><inheritdoc cref="DefenseTurn.Content" path="/summary"/></param>
/// <param name="PhotoTexts">
/// The text read off each photo sent with the message, in page order, before the student edited it. A photo with no
/// text read off it holds an empty one.
/// </param>
/// <param name="Photos">The file names of the pages photographed with the message, in page order.</param>
/// <param name="Drawings">How many drawings the message's photos hold.</param>
/// <param name="IsHintClick"><inheritdoc cref="DefenseTurn.IsHintClick" path="/summary"/></param>
public sealed record SolutionMessage(
    int Number,
    [property: JsonIgnore] Guid TurnId,
    TranscriptRole Role,
    string Text,
    IReadOnlyList<string> PhotoTexts,
    IReadOnlyList<string> Photos,
    int Drawings,
    bool IsHintClick)
{
    /// <summary>
    /// Names the file of one photographed page, as <see cref="Photos"/> lists it.
    /// </summary>
    /// <param name="photoId">The photo.</param>
    /// <returns>The name its file has in private storage.</returns>
    internal static string PageName(Guid photoId) =>
        // The last part of the key the file is kept under
        Path.GetFileName(IDefensePhotoFiles.PhotoKey(photoId));

    /// <summary>
    /// Tells where the page of one name is kept in private storage.
    /// </summary>
    /// <param name="pageName">A name out of <see cref="Photos"/>.</param>
    /// <returns>The object key.</returns>
    public static string PageKey(string pageName) =>
        // The name is the photo's id
        IDefensePhotoFiles.PhotoKey(Guid.Parse(Path.GetFileNameWithoutExtension(pageName)));
}

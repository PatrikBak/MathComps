namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// Which conversations the review queue shows. Every field starts at not narrowing, and the notes filter is the only
/// one that can also narrow to the absence of what it names.
/// </summary>
/// <param name="Unread">True to show only conversations with turns newer than when they were last read.</param>
/// <param name="HasNotes">True for conversations carrying notes, false for those carrying none, null for both.</param>
/// <param name="StudentReported">
/// True to show only conversations where the student reported something wrong with a reply.
/// </param>
/// <param name="StudentFeedback">True to show only conversations the student left feedback on.</param>
/// <param name="UserId">Whose conversations to show, or null for everyone's.</param>
/// <param name="HandoutContentId">Which handout's conversations to show, or null for every handout's.</param>
/// <param name="EnvironmentId">
/// Which environment within that handout to show, or null for every environment in it. Only meaningful alongside
/// <paramref name="HandoutContentId"/>, since an environment's id is unique only within its own handout.
/// </param>
/// <param name="ProblemSlug">
/// Which archive problem's conversations to show, or null for every problem's. Exclusive with
/// <paramref name="HandoutContentId"/>: a conversation is held against one or the other.
/// </param>
/// <param name="WithinDays">
/// How recently the conversation must have moved, in days, or null for however long ago.
/// </param>
/// <param name="PromptVersion">
/// Which examiner settings the conversation ran on, or null for any of them.
/// </param>
/// <param name="CaughtFlaws">
/// Which flaws a guard must have caught in the conversation, or null for any. Every one listed must have been caught,
/// each in any of the conversation's drafts, the ones sent back to be rewritten included.
/// </param>
public record AdminDefenseQueueFilter(
    bool Unread = false,
    bool? HasNotes = null,
    bool StudentReported = false,
    bool StudentFeedback = false,
    Guid? UserId = null,
    string? HandoutContentId = null,
    string? EnvironmentId = null,
    string? ProblemSlug = null,
    int? WithinDays = null,
    string? PromptVersion = null,
    IReadOnlyList<ExaminerFlaw>? CaughtFlaws = null);

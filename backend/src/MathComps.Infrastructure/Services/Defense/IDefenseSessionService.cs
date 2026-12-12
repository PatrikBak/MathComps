using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Localization;
using Microsoft.Extensions.Logging;

namespace MathComps.Infrastructure.Services.Defense;

/// <summary>
/// Runs and persists a user's AI-examiner defense conversations: the greeting each one opens with, opening a session,
/// continuing it turn by turn (each turn runs the examiner engine and records its spend), listing a user's sessions
/// against one target or all of them, rewinding one to an earlier point, and deleting one.
/// Guardrails (input sizes, the photos a message carries, the student's message count, per-user spend) are enforced
/// before any model call.
/// </summary>
public interface IDefenseSessionService
{
    /// <summary>
    /// The examiner's greeting that opens every defense, the line a new session saves as its first turn.
    /// </summary>
    /// <param name="language">The language the student works in.</param>
    /// <returns>The greeting.</returns>
    static string Opener(Language language) =>
        // The greeting from the site's copy
        new LocalizedCopy(language, "defense").Format("opener");

    /// <summary>
    /// Opens a session: seeds the examiner's opener and the student's first message with the photos it carries, runs
    /// the examiner for its reply, and returns the full three-turn conversation.
    /// </summary>
    /// <param name="userId">The user opening the session.</param>
    /// <param name="start">What is being defended and the student's first message.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The created session with its opener, the student turn, and the examiner's reply.</returns>
    Task<DefenseSessionDto> StartAsync(
        Guid userId, DefenseSessionStart start, CancellationToken cancellationToken = default);

    /// <summary>
    /// Continues a session with the student's next message, with the photos it carries, and the examiner's reply to it.
    /// A message sent as a hint click has no text of its own: the site writes it, in the student's language. Where
    /// the examiner's last reply ended the conversation no hint is on offer, so the click goes in as a plain message.
    /// </summary>
    /// <param name="userId">The user the session must belong to.</param>
    /// <param name="sessionId">The session to continue.</param>
    /// <param name="request">The student's next message, the photos it carries and whether it is a hint click.</param>
    /// <param name="language">The language the student works in, which a hint click's line is written in.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The session with the two appended turns.</returns>
    Task<DefenseSessionDto> ContinueAsync(
        Guid userId,
        Guid sessionId,
        ContinueDefenseRequest request,
        Language language,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists a user's sessions against one target, most recently active first, each with its turns.
    /// </summary>
    /// <param name="userId">The user whose sessions to list.</param>
    /// <param name="target">What the sessions defend.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The user's sessions against that target.</returns>
    Task<IReadOnlyList<DefenseSessionDto>> ListAsync(
        Guid userId, DefenseTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Says whether a hint the student asks for now would cost them points, which it does while they are graded on
    /// what the target names and their entry still counts what they send.
    /// </summary>
    /// <param name="userId">The student.</param>
    /// <param name="target">What the conversation defends.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Whether a hint costs points right now.</returns>
    Task<bool> HintCostsPointsAsync(
        Guid userId, DefenseTarget target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists a user's sessions, most recently active first, each summarized to its problem, statement,
    /// last activity, most recent student message, and whether the student is graded on it. A competition
    /// conversation is among them: only the student who held it is ever shown it, and whatever let them hold it,
    /// an entry or preparing the competitions, entitles them to its problems for as long as the embargo runs. A
    /// conversation about a deleted proposal is not.
    /// </summary>
    /// <param name="userId">The user whose sessions to list.</param>
    /// <param name="language">The language to name a competition problem in.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The user's sessions, most recently active first.</returns>
    Task<IReadOnlyList<DefenseSessionListItemDto>> ListAllAsync(
        Guid userId, Language language, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a session and its turns outright. The photos its messages went out with stay, free to go out again.
    /// The session must belong to the user, and must not be one they are graded on.
    /// </summary>
    /// <param name="userId">The user the session must belong to.</param>
    /// <param name="sessionId">The session to delete.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    Task DeleteAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rewinds a session to a chosen point, deleting every turn after it so the conversation can be taken
    /// from there again. The photos the deleted turns went out with are free to go out again. The kept point
    /// must be an examiner turn, so the result awaits the student's next message. The session must belong to
    /// the user, and must not be one they are graded on.
    /// </summary>
    /// <param name="userId">The user the session must belong to.</param>
    /// <param name="sessionId">The session to rewind.</param>
    /// <param name="keepThroughSequence">The sequence of the last turn to keep; every later turn is deleted.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    Task RewindAsync(
        Guid userId, Guid sessionId, int keepThroughSequence, CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when a session does not exist, or exists but belongs to another user (indistinguishable to the caller).
/// </summary>
public sealed class DefenseSessionNotFoundException()
    : MathCompsException(
        "Defense session not found",
        RefusalKind.NotFound,
        LogLevel.Information);

/// <summary>
/// Thrown when a start names a target the site has no content for, in the language asked for. Covers either
/// arm: a handout environment nothing is published under, and a problem with no statement in that language.
/// </summary>
public sealed class DefenseContentNotFoundException()
    : MathCompsException(
        "Statement not found",
        RefusalKind.NotFound,
        LogLevel.Error);

/// <summary>
/// Thrown when a submitted message or problem text exceeds its configured length cap.
/// </summary>
public sealed class DefenseMessageTooLongException()
    : MathCompsException(
        "The message is too long",
        RefusalKind.Invalid,
        LogLevel.Error);

/// <summary>
/// Thrown when the student's message is blank — there's nothing to defend.
/// </summary>
public sealed class DefenseMessageEmptyException()
    : MathCompsException(
        "The message is empty",
        RefusalKind.Invalid,
        LogLevel.Error);

/// <summary>
/// Thrown when a hint click carries text or photos, which <see cref="StartDefenseRequest.IsHintClick"/> rules out.
/// </summary>
public sealed class DefenseHintClickCarriesContentException()
    : MathCompsException(
        "A hint click carries nothing of its own",
        RefusalKind.Invalid,
        LogLevel.Error);

/// <summary>
/// Thrown when the student has sent every message a conversation is given and cannot continue it.
/// </summary>
public sealed class DefenseMessageLimitException()
    : MathCompsException(
        "This defense has reached its message limit",
        RefusalKind.PreconditionUnmet,
        LogLevel.Information);

/// <summary>
/// Thrown when a message carries more photos than one message may.
/// </summary>
public sealed class DefenseTooManyPhotosException()
    : MathCompsException(
        "The message carries too many photos",
        RefusalKind.Invalid,
        LogLevel.Error);

/// <summary>
/// Thrown when a message names a photo it cannot carry: one that isn't there, is another student's, already went out
/// with a message, or is named twice (indistinguishable to the caller).
/// </summary>
public sealed class DefensePhotoNotFoundException()
    : MathCompsException(
        "Photo not found",
        RefusalKind.NotFound,
        LogLevel.Information);

/// <summary>
/// Thrown when a conversation the student is graded on is rewound or deleted. What a student argued where they are
/// graded outlives their opinion of it.
/// </summary>
public sealed class DefenseGradedSessionImmutableException()
    : MathCompsException(
        "A graded conversation cannot be changed",
        RefusalKind.Forbidden,
        LogLevel.Error);

/// <summary>
/// Thrown when a rewind names no cut point at all, or names one that is out of range or is not an examiner
/// turn (so the result would not await the student's next message).
/// </summary>
public sealed class DefenseRewindTargetException()
    : MathCompsException(
        "The rewind point is not valid",
        RefusalKind.Invalid,
        LogLevel.Error);

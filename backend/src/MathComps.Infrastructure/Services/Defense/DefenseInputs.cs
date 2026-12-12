using System.Diagnostics.CodeAnalysis;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Services.Localization;

namespace MathComps.Infrastructure.Services.Defense;

/// <summary>
/// The checks a defense turn's inputs pass before they are used to look anything up. Every one of them refuses
/// a request the caller could fix, so none is a server fault.
/// </summary>
internal static class DefenseInputs
{
    /// <summary>
    /// Settles the text of a student's message: the site's own line when they asked for a hint, and what they typed
    /// otherwise.
    /// </summary>
    /// <param name="content">What the student typed, null when they typed nothing.</param>
    /// <param name="photoIds">The photos the message carries, null when it carries none.</param>
    /// <param name="isHintClick">Whether they sent the message by asking for a hint.</param>
    /// <param name="language">The language the student works in, which the hint line is written in.</param>
    /// <returns>The message's text.</returns>
    /// <exception cref="DefenseHintClickCarriesContentException">Thrown when a hint click carries text or photos.</exception>
    /// <exception cref="DefenseMessageEmptyException">Thrown when a typed message is missing or blank.</exception>
    public static string ResolveMessageText(
        string? content, IReadOnlyList<Guid>? photoIds, bool isHintClick, Language language)
    {
        // A hint click has nothing of its own to say or show
        if (isHintClick)
        {
            // A blank text and an empty list count as nothing
            if (!string.IsNullOrWhiteSpace(content) || photoIds is { Count: > 0 })
                throw new DefenseHintClickCarriesContentException();

            // The site words the click itself
            return new LocalizedCopy(language, "defense").Format("hintRequest");
        }

        // A typed message has to hold something
        EnsureNotBlank(content);

        // What the student typed
        return content;
    }

    /// <summary>
    /// Throws when a value exceeds its length cap.
    /// </summary>
    /// <param name="value">The text to bound.</param>
    /// <param name="maxLength">The most characters allowed.</param>
    public static void EnsureWithinLength(string value, int maxLength)
    {
        // Over the cap is a bad request, not a server error.
        if (value.Length > maxLength)
            throw new DefenseMessageTooLongException();
    }

    /// <summary>
    /// Throws when a message carries more photos than one message may.
    /// </summary>
    /// <param name="photoIds">The photos the message carries, null when it carries none.</param>
    /// <param name="maxPhotos">The most photos one message may carry.</param>
    public static void EnsureWithinPhotoCap(IReadOnlyList<Guid>? photoIds, int maxPhotos)
    {
        // Over the cap is a bad request, not a server error.
        if (photoIds?.Count > maxPhotos)
            throw new DefenseTooManyPhotosException();
    }

    /// <summary>
    /// Throws when what is being defended is missing, or when the target the caller sent cannot address anything.
    /// </summary>
    /// <param name="target">The target to check, null when the request sent null.</param>
    public static void EnsureTargetPresent(DefenseTarget? target)
    {
        // Each arm is addressed by different fields, so each has its own way of naming nothing.
        switch (target)
        {
            // Both halves are needed to locate the environment, so neither may be blank or overlong.
            case HandoutEnvironmentTarget handout:
                EnsureNotBlank(handout.HandoutContentId);
                EnsureNotBlank(handout.EnvironmentId);
                EnsureWithinLength(handout.HandoutContentId, Handout.MaxContentIdChars);
                EnsureWithinLength(handout.EnvironmentId, HandoutEnvironment.MaxContentIdChars);
                break;

            // An empty id addresses no problem.
            case ProblemTarget problem when problem.ProblemId == Guid.Empty:
                throw new DefenseMessageEmptyException();

            // A well-formed problem id needs no bounding: it is a Guid, not text the caller composed.
            case ProblemTarget:
                break;

            // A request sending a null target, or a kind nothing here knows, names nothing to defend.
            default:
                throw new DefenseMessageEmptyException();
        }
    }

    /// <summary>
    /// Throws when a required input is missing or blank.
    /// </summary>
    /// <param name="value">The required input to check.</param>
    private static void EnsureNotBlank([NotNull] string? value)
    {
        // A value left out, empty, or whitespace-only is a bad request, not a server fault.
        if (string.IsNullOrWhiteSpace(value))
            throw new DefenseMessageEmptyException();
    }
}

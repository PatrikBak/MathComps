namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// A request to open a defense conversation: which problem is being defended plus the student's first message.
/// The problem is named rather than supplied — its statement, reference solution and hints are resolved from the
/// site's own content — so the only text a caller contributes to the conversation is their own turn.
/// </summary>
/// <param name="Target"><inheritdoc cref="DefenseTarget" path="/summary"/></param>
/// <param name="Content">The student's first message; left out when it is a hint click, which has no text of its
/// own.</param>
/// <param name="PhotoIds">The photos of handwritten pages whose text the message carries, in page order; left out when
/// it carries none.</param>
/// <param name="IsHintClick">Whether the student sent the message by asking for a hint. The site writes the text of
/// such a message itself, so it carries no <paramref name="Content"/> and no <paramref name="PhotoIds"/>, and one
/// that does is refused.</param>
public record StartDefenseRequest(
    DefenseTarget Target,
    string? Content = null,
    IReadOnlyList<Guid>? PhotoIds = null,
    bool IsHintClick = false);

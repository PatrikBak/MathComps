namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// A request to continue an open defense conversation with the student's next message. The session is identified
/// by the URL route, so the body carries only the message, its photos and whether it is a hint click.
/// </summary>
/// <param name="Content">The student's next message; left out when it is a hint click, which has no text of its
/// own.</param>
/// <param name="PhotoIds"><inheritdoc cref="StartDefenseRequest" path="/param[@name='PhotoIds']"/></param>
/// <param name="IsHintClick">Whether the student sent the message by asking for a hint; see
/// <see cref="StartDefenseRequest.IsHintClick"/> for what a click may carry. Where the examiner's last reply ended the
/// conversation no hint is on offer, so the message goes in as the plain one its text says.</param>
public record ContinueDefenseRequest(
    string? Content = null, IReadOnlyList<Guid>? PhotoIds = null, bool IsHintClick = false);

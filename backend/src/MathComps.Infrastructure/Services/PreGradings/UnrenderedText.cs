namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// A text of the results which the site cannot draw.
/// </summary>
/// <param name="EntryId">The entry of the proposal the text is in, or null for the scheme.</param>
/// <param name="Field">The path to the text, inside its proposal when it is in one.</param>
/// <param name="Reason">Why it doesn't render.</param>
public sealed record UnrenderedText(Guid? EntryId, string Field, string Reason);

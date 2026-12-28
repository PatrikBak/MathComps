namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// Points a solution earns for one thing.
/// </summary>
/// <param name="Points">How many points.</param>
/// <param name="Text">What they are for.</param>
/// <param name="Messages">The messages they rest on.</param>
public record GradePointResult(int Points, string Text, IReadOnlyList<MessageReference> Messages);

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// One thing a solution lacks.
/// </summary>
/// <param name="Text">What it lacks.</param>
/// <param name="Messages">The messages showing it.</param>
public record GradeMissingResult(string Text, IReadOnlyList<MessageReference> Messages);

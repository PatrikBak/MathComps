namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// Checks model ids against the lists of what is still served, so a model is replaced before calls naming it fail or
/// quietly move to a fallback.
/// </summary>
public interface IModelRetirementCheck
{
    /// <summary>
    /// Finds which of the given model ids are no longer offered, or have a retirement day coming up within the warning
    /// window or already past.
    /// </summary>
    /// <param name="modelIds">The ids to check, routes or models on their own.</param>
    /// <param name="now">The instant the window is counted from.</param>
    /// <param name="cancellationToken">A token to cancel the check.</param>
    /// <returns>One finding per id going away, none for an id that stays.</returns>
    Task<IReadOnlyList<ModelRetirementFinding>> FindAsync(
        IReadOnlyCollection<string> modelIds, DateTimeOffset now, CancellationToken cancellationToken);
}

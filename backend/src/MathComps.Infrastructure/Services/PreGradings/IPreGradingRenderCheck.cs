namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// A service that finds the texts of the AI graders' results which the site cannot draw.
/// </summary>
public interface IPreGradingRenderCheck
{
    /// <summary>
    /// Finds every text of one problem's results which would not render.
    /// </summary>
    /// <param name="results">The results.</param>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>Each text at fault, none when everything renders.</returns>
    Task<IReadOnlyList<UnrenderedText>> FindUnrenderedAsync(
        PreGradingResults results, CancellationToken cancellationToken = default);
}

using MathComps.Infrastructure.Services.PreGradings;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// A fake <see cref="IPreGradingRenderCheck"/> which finds what a test tells it to.
/// </summary>
public class FakePreGradingRenderCheck : IPreGradingRenderCheck
{
    /// <summary>
    /// The texts it reports for any results, none unless a test sets them.
    /// </summary>
    public IReadOnlyList<UnrenderedText> Unrendered { get; set; } = [];

    /// <inheritdoc/>
    public Task<IReadOnlyList<UnrenderedText>> FindUnrenderedAsync(
        PreGradingResults results, CancellationToken cancellationToken = default) =>
        // Whatever the test set
        Task.FromResult(Unrendered);
}

namespace MathComps.Infrastructure.Services.Localization;

/// <summary>
/// The source of the competition taxonomy: the tree of competition nodes and what every language calls each of them.
/// </summary>
public interface IMetadataLocalizationService
{
    /// <summary>
    /// Reads the taxonomy as it stands now. The answer is a snapshot: it does not change under the caller, and
    /// nothing added after the read is in it.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The taxonomy.</returns>
    Task<TaxonomyRegistry> ReadRegistryAsync(CancellationToken cancellationToken = default);
}

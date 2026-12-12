namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// Reads the lists that say which models are still served and until when. A list that stopped looking the way it is
/// read fails the read, so a change on its host's side is never taken for a list with nothing going away.
/// </summary>
internal interface IModelCatalogues
{
    /// <summary>
    /// Reads the chat endpoint's own list of the models it carries, as it stands now.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The list.</returns>
    Task<EndpointModelCatalogue> ReadEndpointCatalogueAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads LiteLLM's public list of models, as it stands now.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The list.</returns>
    Task<LiteLlmModelCatalogue> ReadLiteLlmCatalogueAsync(CancellationToken cancellationToken);
}

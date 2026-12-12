namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// The lists of models a retirement day can come from.
/// </summary>
public enum ModelCatalogueKind
{
    /// <summary>
    /// The chat endpoint's own list, <see cref="EndpointModelCatalogue"/>.
    /// </summary>
    Endpoint,

    /// <summary>
    /// LiteLLM's public list, <see cref="LiteLlmModelCatalogue"/>.
    /// </summary>
    LiteLlm,
}

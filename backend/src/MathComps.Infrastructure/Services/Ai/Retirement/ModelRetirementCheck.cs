using MathComps.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// Implements <see cref="IModelRetirementCheck"/> over the lists <see cref="IModelCatalogues"/> reads. The chat
/// endpoint's list decides whether an id is offered at all, and how it lists the id decides what LiteLLM's list is
/// asked about: the host serving it, or the maker of a model on its own. Every list's day counts, the earliest
/// winning, since no list dates every retirement.
/// </summary>
/// <param name="modelCatalogues">The lists of what is served.</param>
/// <param name="modelRetirementSettings">How far ahead a retirement is reported.</param>
internal sealed class ModelRetirementCheck(
    IModelCatalogues modelCatalogues, IOptions<ModelRetirementSettings> modelRetirementSettings)
    : IModelRetirementCheck
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ModelRetirementFinding>> FindAsync(
        IReadOnlyCollection<string> modelIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // The endpoint's own list
        var endpointCatalogue = await modelCatalogues.ReadEndpointCatalogueAsync(cancellationToken);

        // LiteLLM's list
        var liteLlmCatalogue = await modelCatalogues.ReadLiteLlmCatalogueAsync(cancellationToken);

        // How the models are checked
        var settings = modelRetirementSettings.Value;

        // The last day a retirement counts as coming up
        var horizon = DateOnly.FromDateTime((now + settings.WarnAhead).UtcDateTime);

        // What each id is heading for, narrowed to the ids going away
        return
        [
            .. modelIds
                .Select(modelId => Check(
                    modelId, endpointCatalogue, liteLlmCatalogue, settings.LiteLlmProviderNames, horizon))
                .OfType<ModelRetirementFinding>(),
        ];
    }

    /// <summary>
    /// Checks one model id against the lists.
    /// </summary>
    /// <param name="modelId">The id.</param>
    /// <param name="endpointCatalogue">The chat endpoint's own list.</param>
    /// <param name="liteLlmCatalogue">LiteLLM's list.</param>
    /// <param name="liteLlmProviderNames"><inheritdoc cref="ModelRetirementSettings.LiteLlmProviderNames"
    /// path="/summary"/></param>
    /// <param name="horizon">The last day a retirement counts as coming up.</param>
    /// <returns>The finding, or null when the id stays.</returns>
    private static ModelRetirementFinding? Check(
        string modelId,
        EndpointModelCatalogue endpointCatalogue,
        LiteLlmModelCatalogue liteLlmCatalogue,
        IReadOnlyDictionary<string, string> liteLlmProviderNames,
        DateOnly horizon)
    {
        // How the endpoint lists the id, and an id it doesn't list is gone already
        if (endpointCatalogue.Find(modelId) is not { } listing)
            return new UnlistedModel(modelId);

        // The host by LiteLLM's name for it
        var provider = liteLlmProviderNames.GetValueOrDefault(listing.Host, listing.Host);

        // The day each list gives
        (DateOnly? Day, ModelCatalogueKind Source)[] retirements =
        [
            (listing.RetiresOn, ModelCatalogueKind.Endpoint),
            (liteLlmCatalogue.RetirementOf(provider, listing.ModelName), ModelCatalogueKind.LiteLlm),
        ];

        // The earliest of them up to the horizon, if any
        var (comingDay, comingSource) = retirements
            .Where(retirement => retirement.Day <= horizon)
            .OrderBy(retirement => retirement.Day)
            .FirstOrDefault();

        // A retirement coming up, or nothing to report
        return comingDay is { } day ? new RetiringModel(modelId, day, comingSource) : null;
    }
}

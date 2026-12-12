using MathComps.Shared.Extensions;
using MathComps.Shared.Serialization;

namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// The chat endpoint's own list of the models it carries. Each model there lists the routes it is served through,
/// and a route carries the day its host stops serving it, when one is known. So the list answers whether an id is
/// still offered at all, and until when.
/// </summary>
internal sealed class EndpointModelCatalogue
{
    /// <summary>
    /// Every route, by its id.
    /// </summary>
    private readonly Dictionary<string, EndpointModelListing> _routes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Every model on its own, by its id.
    /// </summary>
    private readonly Dictionary<string, EndpointModelListing> _models = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Builds the catalogue from the endpoint's list.
    /// </summary>
    /// <param name="models">The models the list holds.</param>
    private EndpointModelCatalogue(IReadOnlyList<ModelEntry> models)
    {
        // Each model with the routes reaching it
        foreach (var model in models)
        {
            // The day each of the model's routes stops, null for a route with no end in sight
            var retirements = model.Endpoints.Select(route => route.RetirementDate.ToIsoDateOrNull()).ToList();

            // Each route under its own host and name, a route that an alias lists again keeping its first listing
            foreach (var (route, retiresOn) in model.Endpoints.Zip(retirements))
                _routes.TryAdd(route.Id, new EndpointModelListing(route.OwnedBy, route.ModelName, retiresOn));

            // The model on its own goes once its last route does, so it has a day only when every route has one
            var lastRetirement = retirements.Count > 0 && retirements.All(day => day is not null)
                ? retirements.Max()
                : null;

            // The model on its own, listed under its maker
            _models.TryAdd(model.Id, new EndpointModelListing(model.OwnedBy, model.Id, lastRetirement));
        }
    }

    /// <summary>
    /// Reads the catalogue from the endpoint's model list as it answers it, refusing a list missing any field read
    /// from it.
    /// </summary>
    /// <param name="json">The list's JSON.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The catalogue.</returns>
    public static async Task<EndpointModelCatalogue> ReadAsync(Stream json, CancellationToken cancellationToken)
    {
        // The list's models
        var document = await json.FromSnakeCaseJsonAsync<CatalogueDocument>(cancellationToken);

        // The catalogue over them
        return new EndpointModelCatalogue(document.Data);
    }

    /// <summary>
    /// Finds how the endpoint lists one model id, a route or a model on its own.
    /// </summary>
    /// <param name="modelId">The id.</param>
    /// <returns>The listing, or null when the endpoint lists no such id.</returns>
    public EndpointModelListing? Find(string modelId) =>
        // The id as a route, or else as a model on its own
        _routes.GetValueOrDefault(modelId) ?? _models.GetValueOrDefault(modelId);

    /// <summary>
    /// The endpoint's model list.
    /// </summary>
    /// <param name="Data">Every model it carries.</param>
    private sealed record CatalogueDocument(IReadOnlyList<ModelEntry> Data);

    /// <summary>
    /// One model the endpoint carries.
    /// </summary>
    /// <param name="Id">The model's own id.</param>
    /// <param name="OwnedBy">The model's maker.</param>
    /// <param name="Endpoints">The routes it is served through.</param>
    private sealed record ModelEntry(string Id, string OwnedBy, IReadOnlyList<RouteEntry> Endpoints);

    /// <summary>
    /// One route a model is served through.
    /// </summary>
    /// <param name="Id">The route's id, its host before the slash.</param>
    /// <param name="OwnedBy">The route's host.</param>
    /// <param name="ModelName">The name the host knows the model by.</param>
    /// <param name="RetirementDate">The day the host stops serving it, written the ISO way, or null.</param>
    private sealed record RouteEntry(string Id, string OwnedBy, string ModelName, string? RetirementDate);
}

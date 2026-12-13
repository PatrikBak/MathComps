using MathComps.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// Implements <see cref="IModelCatalogues"/> over HTTP. The chat endpoint's list is read from the <c>/models</c>
/// address of the endpoint every chat call goes to, so it is the list those calls are routed against. That address
/// answers without a key. LiteLLM's list is read from the address <see cref="ModelRetirementSettings"/> names.
/// </summary>
/// <param name="httpClientFactory">The factory the client reaching each list comes from.</param>
/// <param name="llmSettings">The settings naming the chat endpoint.</param>
/// <param name="modelRetirementSettings">The settings naming where LiteLLM's list lives.</param>
internal sealed class ModelCatalogues(
    IHttpClientFactory httpClientFactory,
    IOptions<LlmSettings> llmSettings,
    IOptions<ModelRetirementSettings> modelRetirementSettings)
    : IModelCatalogues
{
    /// <summary>
    /// The name of the HTTP client the lists are read with.
    /// </summary>
    public const string HttpClientName = "ModelCatalogues";

    /// <inheritdoc/>
    public Task<EndpointModelCatalogue> ReadEndpointCatalogueAsync(CancellationToken cancellationToken) =>
        // The endpoint's list in its own shape, routes and all
        ReadAsync(
            new Uri($"{llmSettings.Value.BaseUrl}/models"), EndpointModelCatalogue.ReadAsync, cancellationToken);

    /// <inheritdoc/>
    public Task<LiteLlmModelCatalogue> ReadLiteLlmCatalogueAsync(CancellationToken cancellationToken) =>
        // LiteLLM's list as published
        ReadAsync(
            modelRetirementSettings.Value.LiteLlmCatalogueUrl, LiteLlmModelCatalogue.ReadAsync, cancellationToken);

    /// <summary>
    /// Reads one list from its address.
    /// </summary>
    /// <typeparam name="TCatalogue">The catalogue the list holds.</typeparam>
    /// <param name="address">Where the list lives.</param>
    /// <param name="readCatalogue">A function which reads the catalogue out of the list's JSON.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The catalogue.</returns>
    private async Task<TCatalogue> ReadAsync<TCatalogue>(
        Uri address,
        Func<Stream, CancellationToken, Task<TCatalogue>> readCatalogue,
        CancellationToken cancellationToken)
    {
        // The client reaching the list
        using var httpClient = httpClientFactory.CreateClient(HttpClientName);

        // The list, read whole within the client's timeout, so a transfer that stalls fails the read
        using var answer = await httpClient.GetAsync(address, cancellationToken);

        // A refusal fails the read
        answer.EnsureSuccessStatusCode();

        // The list's body
        await using var json = await answer.Content.ReadAsStreamAsync(cancellationToken);

        // The catalogue it holds
        return await readCatalogue(json, cancellationToken);
    }
}

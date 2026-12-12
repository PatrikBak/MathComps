using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Services.Ai.Retirement;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Ai;

/// <summary>
/// Tests the <see cref="IModelRetirementCheck"/> as its registration wires it, over the model lists as their hosts
/// answer them, trimmed from the real ones read on 2026-12-12. The lists date different retirements, so a lookup that
/// asks the wrong list, or asks about the wrong host, reports a model as safe that is going away, or raises an alarm
/// about one that stays.
/// </summary>
public class ModelRetirementCheckTests
{
    /// <summary>
    /// Each kind of id is judged by the list that knows it. A route the endpoint dates is reported by its date; a route
    /// only LiteLLM dates, the way the endpoint missed Argon's, is reported by LiteLLM's. A route on a host keeping the
    /// model longer than its maker stays quiet. A model on its own is asked about through its maker, and an id the
    /// endpoint no longer lists is gone.
    /// </summary>
    [Fact]
    public async Task Each_model_is_judged_by_the_list_that_dates_it()
    {
        // The check over the fixture lists.
        await using var provider = BuildProvider();

        // Check one id of each kind on 2026-11-20.
        var findings = await provider.GetRequiredService<IModelRetirementCheck>().FindAsync(
            modelIds:
            [
                "openai/gpt-5-mini",
                "google/gemini-4-argon",
                "azure/gpt-5-mini",
                "gpt-5-mini",
                "openai/gpt-9-imaginary",
            ],
            new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // OpenAI's own route, dated by the endpoint; Argon, dated by LiteLLM alone; Azure's route, kept until 2027,
        // left out; the model on its own, dated by its maker in LiteLLM; and the id nobody lists.
        Assert.Equal<ModelRetirementFinding>(
            [
                new RetiringModel("openai/gpt-5-mini", new DateOnly(2026, 12, 11), ModelCatalogueKind.Endpoint),
                new RetiringModel("google/gemini-4-argon", new DateOnly(2026, 12, 15), ModelCatalogueKind.LiteLlm),
                new RetiringModel("gpt-5-mini", new DateOnly(2026, 12, 11), ModelCatalogueKind.LiteLlm),
                new UnlistedModel("openai/gpt-9-imaginary"),
            ],
            findings);
    }

    /// <summary>
    /// LiteLLM files some routes under a provider of its own while their keys still start with the host's usual name:
    /// Vertex's Claude models sit under <c>vertex_ai-anthropic_models</c> as <c>vertex_ai/claude-haiku-4-5</c>. Only
    /// LiteLLM dates that route, so a lookup missing the key leaves Haiku's retirement unreported.
    /// </summary>
    [Fact]
    public async Task A_date_filed_under_another_provider_is_found_by_its_key()
    {
        // The check over the fixture lists.
        await using var provider = BuildProvider();

        // Check Haiku's Vertex route on 2027-02-01.
        var findings = await provider.GetRequiredService<IModelRetirementCheck>().FindAsync(
            modelIds: ["vertex/claude-haiku-4-5"],
            new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        // Reported by LiteLLM's day for it.
        Assert.Equal<ModelRetirementFinding>(
            [new RetiringModel("vertex/claude-haiku-4-5", new DateOnly(2027, 2, 28), ModelCatalogueKind.LiteLlm)],
            findings);
    }

    /// <summary>
    /// A retirement on the window's last day is reported, one a day past it is not, and one already gone by still is.
    /// Argon retires on 2026-12-15, the last day of a 30-day window counted from 2026-11-15.
    /// </summary>
    /// <param name="now">The instant the check runs at.</param>
    /// <param name="reported">Whether Argon is reported.</param>
    [Theory]
    [InlineData("2026-11-15T00:00:00Z", true)]
    [InlineData("2026-11-14T23:59:59Z", false)]
    [InlineData("2026-12-20T00:00:00Z", true)]
    public async Task A_retirement_counts_once_the_window_reaches_its_day(string now, bool reported)
    {
        // The check over the fixture lists.
        await using var provider = BuildProvider();

        // Check Argon at that instant.
        var findings = await provider.GetRequiredService<IModelRetirementCheck>().FindAsync(
            modelIds: ["google/gemini-4-argon"],
            DateTimeOffset.Parse(now, CultureInfo.InvariantCulture),
            CancellationToken.None);

        // Reported exactly when the window reaches its day.
        Assert.Equal(reported, findings.Count == 1);
    }

    /// <summary>
    /// The endpoint's list carries every field the check reads on every model and route, so one renamed on their side
    /// fails the check rather than reading as a route that never retires.
    /// </summary>
    [Fact]
    public async Task An_endpoint_list_with_a_renamed_field_fails_the_check()
    {
        // The check over the fixture lists, the endpoint's retirement dates under another name.
        await using var provider = BuildProvider(renamedField: "retirement_date");

        // Checking refuses the endpoint's list.
        await Assert.ThrowsAsync<JsonException>(() => provider
            .GetRequiredService<IModelRetirementCheck>()
            .FindAsync(
                modelIds: ["google/gemini-4-argon"],
                new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero),
                CancellationToken.None));
    }

    /// <summary>
    /// LiteLLM's list dates only some of its entries, so a renamed date field leaves each entry looking undated. A list
    /// dating no entry at all fails the check, since the real one dates many.
    /// </summary>
    [Fact]
    public async Task A_LiteLLM_list_with_a_renamed_field_fails_the_check()
    {
        // The check over the fixture lists, LiteLLM's dates under another name.
        await using var provider = BuildProvider(renamedField: "deprecation_date");

        // Checking refuses LiteLLM's list.
        await Assert.ThrowsAsync<InvalidDataException>(() => provider
            .GetRequiredService<IModelRetirementCheck>()
            .FindAsync(
                modelIds: ["google/gemini-4-argon"],
                new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero),
                CancellationToken.None));
    }

    /// <summary>
    /// Builds a provider holding the check, looking 30 days ahead, with no key for the chat endpoint and both lists'
    /// hosts answered by <see cref="FixtureLists"/>.
    /// </summary>
    /// <param name="renamedField">A field the lists' hosts renamed, or null for the lists as they are.</param>
    /// <returns>The provider, which the caller disposes.</returns>
    private static ServiceProvider BuildProvider(string? renamedField = null)
    {
        // The chat endpoint without a key, and the check's settings with the hosts LiteLLM names its own way
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:BaseUrl"] = FixtureLists.EndpointUrl,
                ["ModelRetirement:PollInterval"] = "1.00:00:00",
                ["ModelRetirement:WarnAhead"] = "30.00:00:00",
                ["ModelRetirement:LiteLlmCatalogueUrl"] = FixtureLists.LiteLlmCatalogueUrl,
                ["ModelRetirement:LiteLlmProviderNames:google"] = "gemini",
                ["ModelRetirement:LiteLlmProviderNames:vertex"] = "vertex_ai",
            })
            .Build();

        // The chat stack and the check, with every HTTP client sending to the fixtures
        return new ServiceCollection()
            .ConfigureHttpClientDefaults(client =>
                client.ConfigurePrimaryHttpMessageHandler(() => new FixtureLists(renamedField)))
            .AddLlmChat(configuration)
            .AddModelRetirementCheck(configuration)
            .BuildServiceProvider();
    }

    /// <summary>
    /// A stand-in for the hosts of both lists, answering each list's address with its fixture file.
    /// </summary>
    /// <param name="renamedField">A field renamed wherever the fixtures carry it, or null for them as they are.</param>
    private sealed class FixtureLists(string? renamedField) : HttpMessageHandler
    {
        /// <summary>
        /// The chat endpoint's address.
        /// </summary>
        public const string EndpointUrl = "https://endpoint.test/v3";

        /// <summary>
        /// The address of LiteLLM's list.
        /// </summary>
        public const string LiteLlmCatalogueUrl = "https://litellm.test/models.json";

        /// <inheritdoc/>
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // The fixture standing in for the list asked for
            var fixture = request.RequestUri?.AbsoluteUri switch
            {
                $"{EndpointUrl}/models" => "endpoint-models.json",
                LiteLlmCatalogueUrl => "litellm-models.json",
                var address => throw new InvalidOperationException($"No list lives at {address}."),
            };

            // Its text
            var json = await File.ReadAllTextAsync(TestFixtures.PathOf("ModelCatalogues", fixture), cancellationToken);

            // With the field renamed, where one is
            var served = renamedField is null
                ? json
                : json.Replace($"\"{renamedField}\":", $"\"{renamedField}_renamed\":");

            // Answered with it
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(served, Encoding.UTF8, "application/json"),
            };
        }
    }
}

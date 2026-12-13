using MathComps.Shared.Extensions;
using MathComps.Shared.Serialization;

namespace MathComps.Infrastructure.Services.Ai.Retirement;

/// <summary>
/// LiteLLM's public list of models, which carries the day many hosts stop serving a model. It knows some retirements
/// the chat endpoint's own list leaves out, a model's maker retiring it from its own service among them.
/// </summary>
internal sealed class LiteLlmModelCatalogue
{
    /// <summary>
    /// The day each dated model stops being served, by its provider and name joined with a slash, and by the list's own
    /// key for it.
    /// </summary>
    private readonly Dictionary<string, DateOnly> _retirements = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Builds the catalogue from the list's entries.
    /// </summary>
    /// <param name="entries">Each entry, by the list's own key for it.</param>
    private LiteLlmModelCatalogue(IReadOnlyDictionary<string, ModelEntry> entries)
    {
        // Each entry the list dates
        foreach (var (key, entry) in entries)
        {
            // The day it stops, skipped when the list gives none or writes something else in its place
            if (entry.LitellmProvider is not { } provider || entry.DeprecationDate.ToIsoDateOrNull() is not { } day)
                continue;

            // The model's name: the key past its provider and a slash, or the whole key where it names no provider
            var name = key.StartsWith($"{provider}/", StringComparison.OrdinalIgnoreCase)
                ? key[(provider.Length + 1)..]
                : key;

            // Kept under its provider and name
            _retirements.TryAdd($"{provider}/{name}", day);

            // And under the key as written, which is where a host's usual name still stands when the list files the
            // model under a provider of its own
            _retirements.TryAdd(key, day);
        }

        // A list dating no model has changed the fields read from it, since it always dates many
        if (_retirements.Count == 0)
            throw new InvalidDataException("LiteLLM's model list dates no model, so its format has changed.");
    }

    /// <summary>
    /// Reads the catalogue from the list as LiteLLM publishes it, refusing a list that dates no model. Only some
    /// entries carry a date, so a list dating none is one whose format changed.
    /// </summary>
    /// <param name="json">The list's JSON.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The catalogue.</returns>
    public static async Task<LiteLlmModelCatalogue> ReadAsync(Stream json, CancellationToken cancellationToken)
    {
        // The list's entries
        var entries = await json.FromSnakeCaseJsonAsync<Dictionary<string, ModelEntry>>(cancellationToken);

        // The catalogue over them
        return new LiteLlmModelCatalogue(entries);
    }

    /// <summary>
    /// Finds the day a host stops serving a model.
    /// </summary>
    /// <param name="provider">The host, by the list's name for it.</param>
    /// <param name="modelName">The name the host knows the model by.</param>
    /// <returns>The day, or null when the list dates no such model.</returns>
    public DateOnly? RetirementOf(string provider, string modelName) =>
        // The model's day, if it has one
        _retirements.TryGetValue($"{provider}/{modelName}", out var day) ? day : null;

    /// <summary>
    /// One model in the list, the fields this catalogue reads.
    /// </summary>
    /// <param name="LitellmProvider">Who serves it, by the list's name for them, or null where the list names
    /// nobody.</param>
    /// <param name="DeprecationDate">The day it stops being served, written the ISO way, or null where the list gives
    /// none.</param>
    private sealed record ModelEntry(string? LitellmProvider = null, string? DeprecationDate = null);
}

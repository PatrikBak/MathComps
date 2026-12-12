using MathComps.Infrastructure.Services.Ai.Retirement;

namespace MathComps.Api.Workers;

/// <summary>
/// A model a chat step names going away, reported as an error of its own so it is fixed in the configuration before
/// calls naming it fail or quietly move to a fallback.
/// </summary>
/// <param name="finding">What the model is heading for.</param>
/// <param name="steps">The configuration paths of the steps naming the model.</param>
internal sealed class ModelRetirementException(ModelRetirementFinding finding, IReadOnlyList<string> steps)
    : Exception(Describe(finding, steps))
{
    /// <summary>
    /// What the model is heading for.
    /// </summary>
    public ModelRetirementFinding Finding { get; } = finding;

    /// <summary>
    /// Says what a finding means for the steps naming its model.
    /// </summary>
    /// <param name="finding">The finding.</param>
    /// <param name="steps">The configuration paths of the steps naming the model.</param>
    /// <returns>The sentence.</returns>
    private static string Describe(ModelRetirementFinding finding, IReadOnlyList<string> steps)
    {
        // The model and where it is named
        var subject = $"{finding.ModelId}, named by {string.Join(", ", steps)},";

        // What it is heading for
        return finding switch
        {
            // A day coming up or past, with the list giving it
            RetiringModel retiring =>
                $"{subject} has the retirement date {retiring.RetiresOn:yyyy-MM-dd} in {ListName(retiring.Source)}.",

            // Gone from the endpoint already
            UnlistedModel => $"{subject} is not in the chat endpoint's model list, so a call naming it has nothing "
                + "to route to.",

            _ => throw new ArgumentOutOfRangeException(nameof(finding), finding, "Unknown model retirement finding."),
        };
    }

    /// <summary>
    /// Names a list of models for a sentence.
    /// </summary>
    /// <param name="source">The list.</param>
    /// <returns>The list's name.</returns>
    private static string ListName(ModelCatalogueKind source) => source switch
    {
        // Known lists
        ModelCatalogueKind.Endpoint => "the chat endpoint's model list",
        ModelCatalogueKind.LiteLlm => "LiteLLM's model list",

        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown model list."),
    };
}

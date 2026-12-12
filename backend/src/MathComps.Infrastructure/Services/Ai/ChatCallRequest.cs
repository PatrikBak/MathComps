using MathComps.Infrastructure.Options;

namespace MathComps.Infrastructure.Services.Ai;

/// <summary>
/// One chat call's request: the step it serves, the messages that make it up, the routing it takes, and the limits
/// it runs under.
/// </summary>
/// <param name="StepName">The name of the step the call serves.</param>
/// <param name="SystemPrompt">The system message: instructions and any grounding; null to send none, leaving the
/// instructions to the user message.</param>
/// <param name="UserMessage"><inheritdoc cref="ChatUserMessage" path="/summary"/></param>
/// <param name="Model">The model to route this call to, in <c>vendor/model</c> form.</param>
/// <param name="FallbackModels">Backup models to try in order, each in <c>vendor/model</c> form, when
/// <paramref name="Model"/> fails on the provider's side; empty to send no fallback field.</param>
/// <param name="ReasoningEffort">The reasoning-effort level for this call, or null to send no reasoning field.</param>
/// <param name="MaxOutputTokens">A cap on the reply's output tokens, reasoning included, or null for the model's
/// default.</param>
public record ChatCallRequest(
    string StepName,
    string? SystemPrompt,
    ChatUserMessage UserMessage,
    string Model,
    IReadOnlyList<string> FallbackModels,
    string? ReasoningEffort,
    int? MaxOutputTokens)
{
    /// <summary>
    /// Builds the request for a configured step: the step supplies the routing and the limits, the caller the step's
    /// name and the messages.
    /// </summary>
    /// <param name="stepName"><inheritdoc cref="ChatCallRequest" path="/param[@name='StepName']"/></param>
    /// <param name="step">The routing and limits the step runs under.</param>
    /// <param name="systemPrompt">The system message: instructions and any grounding; null to send none.</param>
    /// <param name="userMessage"><inheritdoc cref="ChatUserMessage" path="/summary"/></param>
    /// <returns>The request, ready to send.</returns>
    public static ChatCallRequest For(
        string stepName,
        ChatStepSettings step,
        string? systemPrompt,
        ChatUserMessage userMessage) =>
        new(
            stepName,
            systemPrompt,
            userMessage,
            step.Model,
            step.FallbackModels,
            step.ReasoningEffort,
            step.MaxOutputTokens);

    /// <summary>
    /// Tells which entry of the call's chain answered it, from the route the endpoint reports serving it. An entry
    /// naming a model on its own matches no route, since the endpoint reports the host it picked for it.
    /// </summary>
    /// <param name="servedRoute">The route the endpoint reports serving the call, in <c>vendor/model</c> form, or null
    /// when the reply reports none.</param>
    /// <returns>The entry that answered, the first one matching when several do.</returns>
    internal ChainLink ServedBy(string? servedRoute)
    {
        // A reply that reports no route
        if (servedRoute is null)
            return ChainLink.Unreported;

        // Every model the call may be answered by, in the order the endpoint tries them
        string[] chain = [Model, .. FallbackModels];

        // Where the serving route sits in the chain
        var position = Array.FindIndex(
            chain, entry => string.Equals(entry, servedRoute, StringComparison.OrdinalIgnoreCase));

        // The entry that position names
        return position switch
        {
            // Nowhere in the chain
            < 0 => ChainLink.Unlisted,

            // The model the call routes to
            0 => ChainLink.Primary,

            // The final fallback
            _ when position == chain.Length - 1 => ChainLink.LastFallback,

            // A fallback with another behind it
            _ => ChainLink.Fallback,
        };
    }
}

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using MathComps.Infrastructure.Options;
using MathComps.Shared.Serialization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using Polly;
using Polly.Retry;
using ChatCompletion = OpenAI.Chat.ChatCompletion;
using ChatCompletionOptions = OpenAI.Chat.ChatCompletionOptions;

namespace MathComps.Infrastructure.Services.Ai;

/// <summary>
/// Implements <see cref="ILlmChatCaller"/> over an <see cref="OpenAIClient"/> pointed at the configured
/// OpenAI-compatible endpoint. Derives a model-bound client per call, sets the reasoning level on the request, patches
/// the fallback chain onto its raw body, and retries a configured number of times because the endpoint occasionally
/// hands back an unusable response, so a retry draws a fresh one. A reply that hit the output-token cap is retried the
/// same way, and so is a reply holding a NUL character, which is never real text. A structured reply is bound only
/// after <see cref="JsonExtensions.DoubleControlEscapes"/> restores the commands the model wrote with one backslash
/// before a letter JSON reads as a control character. A call that outlasts <see cref="LlmSettings.RequestTimeout"/>
/// comes out as a <see cref="ModelTimeoutException"/>. Each reply's billed cost is folded into the spend tally as it
/// lands, retries included, and each attempt is logged with its step, its model and how long it took. A usable reply's
/// line also says which <see cref="ChainLink"/> answered, read off the route the endpoint's request metadata reports
/// serving it, and is a warning when that is anything but the primary.
/// </summary>
/// <remarks>
/// The retry and the fallback chain cover different failures: a retry re-draws when a reply came back unusable,
/// having already been paid for, while the chain is the endpoint's own answer to the requested model never replying.
/// </remarks>
/// <param name="openAIClient">The connection to the configured endpoint; each call derives its model-bound client
/// from it.</param>
/// <param name="spendTracker">The tally every reply's billed cost is folded into.</param>
/// <param name="logger">The logger.</param>
/// <param name="settings">The connection settings, carrying the retry count and delay the pipeline is built from.</param>
public class LlmChatCaller(
    OpenAIClient openAIClient,
    ILlmSpendTracker spendTracker,
    ILogger<LlmChatCaller> logger,
    IOptions<LlmSettings> settings)
    : ILlmChatCaller
{
    /// <summary>
    /// The resilience pipeline every call runs through, re-issuing a failed call on any non-cancellation fault. A retry
    /// count below one means no retries — the call runs once through an empty pipeline.
    /// </summary>
    /// <remarks>
    /// The endpoint caps requests per second, and a caller that fans out fills that budget at once, so several calls
    /// are refused at the same instant. Jitter is what keeps their retries from landing in the same second.
    /// </remarks>
    private readonly ResiliencePipeline _retryPipeline = settings.Value.MaxRetries < 1
        ? ResiliencePipeline.Empty
        : new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<Exception>(
                    exception => exception is not OperationCanceledException),
                MaxRetryAttempts = settings.Value.MaxRetries,
                BackoffType = DelayBackoffType.Exponential,
                Delay = settings.Value.RetryDelay,
                UseJitter = true,
            })
            .Build();

    /// <inheritdoc/>
    public Task<ChatCallResult<TResponse>> CompleteAsync<TResponse>(
        ChatCallRequest request, CancellationToken cancellationToken = default)
    {
        // Issues the schema-constrained request, its schema derived from the same options the reply is bound with.
        static async Task<ChatResponse> SendAsync(
            IChatClient chatClient, ChatMessage[] messages, ChatOptions? options, CancellationToken retryToken) =>
            await chatClient.GetResponseAsync<TResponse>(
                messages,
                AIJsonUtilities.DefaultOptions,
                options,
                useJsonSchemaResponseFormat: true,
                cancellationToken: retryToken);

        // The JSON escape for a NUL character, the one form a NUL can take in a body that binds.
        const string escapedNul = @"\u0000";

        // Reads the bound reply off the response that send produces, throwing when it is unusable.
        static TResponse ReadResult(ChatResponse response)
        {
            // A body escaping a NUL into one of its strings is unusable.
            if (response.Text.Contains(escapedNul, StringComparison.Ordinal))
                throw new InvalidOperationException("The reply carried a NUL character.");

            // The same reply, with each control escape turned back into the command the model started with it.
            var restored = new ChatResponse(new ChatMessage(ChatRole.Assistant, response.Text.DoubleControlEscapes()));

            // Bind the reply with the options its schema came from; the read throws when the body won't bind.
            return new ChatResponse<TResponse>(restored, AIJsonUtilities.DefaultOptions).Result;
        }

        // Hand the pair to the shared request/accounting/retry core.
        return RunAsync(request, SendAsync, ReadResult, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ChatCallResult<string>> CompleteTextAsync(
        ChatCallRequest request, CancellationToken cancellationToken = default)
    {
        // Issues an unconstrained request: the completion's own text is the payload, so nothing re-escapes it.
        static async Task<ChatResponse> SendAsync(
            IChatClient chatClient, ChatMessage[] messages, ChatOptions? options, CancellationToken retryToken) =>
            await chatClient.GetResponseAsync(messages, options, retryToken);

        // Reads the reply's text, throwing when it is as unusable as a body that won't bind.
        static string ReadText(ChatResponse response)
        {
            // A blank draw is unusable.
            if (string.IsNullOrWhiteSpace(response.Text))
                throw new InvalidOperationException("The reply came back with no text.");

            // A draw holding a NUL character is unusable too.
            if (response.Text.Contains('\0'))
                throw new InvalidOperationException("The reply carried a NUL character.");

            // The text, trimmed.
            return response.Text.Trim();
        }

        // Hand the pair to the shared request/accounting/retry core.
        return RunAsync(request, SendAsync, ReadText, cancellationToken);
    }

    /// <summary>
    /// Runs one completion through the retry pipeline, whatever shape the reply is read in: derives the model-bound
    /// client, builds the per-call options and the messages, and on every attempt folds the billing in before
    /// judging the reply, so a rejected attempt still counts.
    /// </summary>
    /// <typeparam name="TResult">The shape the reply is read into.</typeparam>
    /// <param name="request">The call's messages, the model it routes to, and its limits.</param>
    /// <param name="send">Issues the request against the model-bound client.</param>
    /// <param name="read">Pulls the result out of the reply, throwing when the reply is unusable.</param>
    /// <param name="cancellationToken">A token to cancel the call.</param>
    /// <returns>The read reply together with the call's billed cost and token usage.</returns>
    private async Task<ChatCallResult<TResult>> RunAsync<TResult>(
        ChatCallRequest request,
        Func<IChatClient, ChatMessage[], ChatOptions?, CancellationToken, Task<ChatResponse>> send,
        Func<ChatResponse, TResult> read,
        CancellationToken cancellationToken)
    {
        // The model-bound client for this call, derived from the shared connection.
        var chatClient = openAIClient.GetChatClient(request.Model).AsIChatClient();

        // Whether this call carries a reasoning level or a fallback chain, both of which are set on the OpenAI request
        // options.
        var needsRawRepresentation =
            !string.IsNullOrWhiteSpace(request.ReasoningEffort) || request.FallbackModels.Count > 0;

        // The per-call options carry the output-token cap and the OpenAI request options; with neither, the request
        // uses its default body.
        var options = request.MaxOutputTokens is null && !needsRawRepresentation
            ? null
            : new ChatOptions
            {
                MaxOutputTokens = request.MaxOutputTokens,
                RawRepresentationFactory = needsRawRepresentation ? _ => BuildRawRepresentation(request) : null,
            };

        // The user message: the input the model acts on, its text and images in their order.
        var userMessage = new ChatMessage(ChatRole.User, [.. request.UserMessage.Parts.Select(ToContent)]);

        // The messages sent: the instructions as system when the call carries any, then the user message.
        ChatMessage[] messages = request.SystemPrompt is null
            ? [userMessage]
            : [new ChatMessage(ChatRole.System, request.SystemPrompt), userMessage];

        // Every attempt's billing, summed across retries: a rejected attempt still billed, so the returned
        // usage must count it too.
        var accumulatedUsage = ModelUsage.Zero;

        // How many attempts this call has made so far.
        var attempts = 0;

        try
        {
            // Run request and reading inside the retry boundary: an unusable reply fails at the read, after the HTTP
            // call already succeeded, so the read must be re-issued along with the request.
            return await _retryPipeline.ExecuteAsync(async retryToken =>
            {
                // This attempt's number, counted from one.
                var attempt = ++attempts;

                // Time the attempt, so a slow or hung model shows in the log.
                var stopwatch = Stopwatch.StartNew();

                // Make the attempt, logging however it ends.
                try
                {
                    // Issue this attempt's request.
                    var response = await send(chatClient, messages, options, retryToken);

                    // The model that answered, which a fallback chain can route past the primary. A reply naming none
                    // leaves the model asked for as the closest thing to true.
                    var servedModel =
                        response.RawRepresentation is ChatCompletion served
                        && !string.IsNullOrWhiteSpace(served.Model)
                            ? served.Model
                            : request.Model;

                    // What this attempt billed.
                    var usage = ReadUsage(response);

                    // Fold it in before any verdict on the reply, so a rejected attempt still counts — in both the
                    // process-wide tally and the usage this call ultimately returns.
                    accumulatedUsage += usage;
                    spendTracker.Add(usage.Cost);

                    // A Length finish means the reply hit the token cap before finishing; throw so the retry draws a
                    // fresh sample.
                    if (response.FinishReason == ChatFinishReason.Length)
                        throw new InvalidOperationException(
                            "The reply hit the output-token cap before finishing; raise MaxOutputTokens for this step.");

                    // Read the result out of the reply, which throws when the reply is unusable.
                    var result = read(response);

                    // Which entry of the chain answered, by the route the endpoint reports serving it.
                    var servedBy = request.ServedBy(ReadServedRoute(response));

                    // The attempt that came back usable.
                    logger.Log(
                        AnsweredLevel(servedBy),
                        "Model step {Step} attempt {Attempt} on {Model} answered by {ServedModel} ({ServedBy}) "
                        + "in {ElapsedMs} ms",
                        request.StepName, attempt, request.Model, servedModel, servedBy, stopwatch.ElapsedMilliseconds);

                    // Pair the result with what answered and everything this call billed, retries included.
                    return new ChatCallResult<TResult>(result, servedModel, accumulatedUsage);
                }
                catch (Exception exception) when (!retryToken.IsCancellationRequested)
                {
                    // The attempt that failed, a timeout included, before the retry decides what comes next.
                    logger.LogWarning(
                        exception,
                        "Model step {Step} attempt {Attempt} on {Model} failed after {ElapsedMs} ms",
                        request.StepName, attempt, request.Model, stopwatch.ElapsedMilliseconds);

                    // Hand the failure to the retry.
                    throw;
                }
                catch (OperationCanceledException)
                {
                    // The attempt its caller called off.
                    logger.LogInformation(
                        "Model step {Step} attempt {Attempt} on {Model} cancelled after {ElapsedMs} ms",
                        request.StepName, attempt, request.Model, stopwatch.ElapsedMilliseconds);

                    // Pass the cancellation on.
                    throw;
                }
            }, cancellationToken);
        }
        // A cancellation the caller didn't ask for is the request timeout running out.
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The endpoint didn't answer in time.
            throw new ModelTimeoutException();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Retries exhausted — surface the failure with context for the caller to log.
            throw new InvalidOperationException(
                $"Chat model error after {settings.Value.MaxRetries + 1} attempts: {exception.Message}", exception);
        }
    }

    /// <summary>
    /// Reads what one attempt billed off the provider's native response: the endpoint's cost alongside the prompt,
    /// completion, reasoning and cache-served token counts, each left at zero when the raw body doesn't carry it.
    /// </summary>
    /// <param name="response">The reply whose raw body carries the billing.</param>
    /// <returns>The attempt's billed cost and token counts.</returns>
    private static ModelUsage ReadUsage(ChatResponse response)
    {
        // What this call billed, left at zero unless the raw body exposes it below.
        decimal cost = 0;
        var promptTokens = 0;
        var cachedPromptTokens = 0;
        var completionTokens = 0;
        var reasoningTokens = 0;

        // The endpoint's cost is read through Patch, the SDK's sanctioned hook for fields it doesn't model;
        // SCME0001 marks Patch experimental (its shape may change in a later SDK), so the suppression is
        // scoped to this block.
#pragma warning disable SCME0001

        // RawRepresentation is the provider's native response behind the Microsoft.Extensions.AI abstraction,
        // typed as object? — it's an OpenAI ChatCompletion only when that client answered directly. Put any
        // other IChatClient in the pipeline (a test fake, or middleware that doesn't forward the raw body), or
        // let the SDK hand back null, and it's a different type with no usage to read, so cost/tokens stay zero.
        if (response.RawRepresentation is ChatCompletion completion)
        {
            // The endpoint prices the reply at the raw body's top level.
            if (completion.Patch.TryGetValue("$.cost"u8, out decimal billed))
                cost = billed;

            // The prompt (input) token count comes straight off the completion's usage.
            promptTokens = completion.Usage?.InputTokenCount ?? 0;

            // The cache-served prompt tokens ride in the prompt detail, a discounted subset of that count;
            // missing when caching isn't active, leaving it zero.
            if (completion.Patch.TryGetValue("$.usage.prompt_tokens_details.cached_tokens"u8, out int cached))
                cachedPromptTokens = cached;

            // The completion (output) token count comes straight off the completion's usage.
            completionTokens = completion.Usage?.OutputTokenCount ?? 0;

            // The reasoning tokens ride in the completion detail, the thinking portion already counted within
            // that count; missing when the model reports none, leaving it zero.
            if (completion.Patch.TryGetValue("$.usage.completion_tokens_details.reasoning_tokens"u8, out int reasoning))
                reasoningTokens = reasoning;
        }
#pragma warning restore SCME0001

        // Hand back what this attempt cost and consumed.
        return new ModelUsage(cost, promptTokens, completionTokens, reasoningTokens, cachedPromptTokens);
    }

    /// <summary>
    /// Reads the route that served a reply off the endpoint's request metadata. The metadata lists every attempt with
    /// its route, and numbers the one that served from one. A reply the endpoint answers from its cache carries no
    /// metadata.
    /// </summary>
    /// <param name="response">The reply whose raw body may carry the metadata.</param>
    /// <returns>The route, in <c>vendor/model</c> form, or null when the reply reports none.</returns>
    private static string? ReadServedRoute(ChatResponse response)
    {
        // The metadata is read through Patch, the SDK's sanctioned hook for fields it doesn't model; SCME0001 marks it
        // experimental, so the suppression is scoped to this method.
#pragma warning disable SCME0001

        // A reply naming no serving attempt reports no route.
        if (response.RawRepresentation is not ChatCompletion completion
            || !completion.Patch.TryGetValue("$.edenai_metadata.attempt"u8, out int attempt)
            || attempt < 1)
            return null;

        // Where the serving attempt's route sits in the reply.
        var routePath = Encoding.UTF8.GetBytes($"$.edenai_metadata.attempts[{attempt - 1}].model");

        // The route, when the reply names one there.
        return completion.Patch.TryGetValue(routePath, out string? route) ? route : null;
#pragma warning restore SCME0001
    }

    /// <summary>
    /// The level a usable reply is logged at: a warning when anything but the primary answered, or when the reply
    /// doesn't say, since a model other than the one the call was routed to may then have answered it.
    /// </summary>
    /// <param name="servedBy">The entry of the chain that answered.</param>
    /// <returns>The level.</returns>
    private static LogLevel AnsweredLevel(ChainLink servedBy) => servedBy switch
    {
        ChainLink.Primary => LogLevel.Information,
        ChainLink.Fallback or ChainLink.LastFallback or ChainLink.Unlisted or ChainLink.Unreported => LogLevel.Warning,
        _ => throw new ArgumentOutOfRangeException(nameof(servedBy), servedBy, "Unknown chain link."),
    };

    /// <summary>
    /// Builds the OpenAI request options carrying the call's reasoning level and its fallback chain. The level rides in
    /// the SDK's own reasoning-effort field. The SDK has no field for the chain, so it is patched as a top-level field
    /// straight into the outgoing JSON body via the options' JSON patch.
    /// </summary>
    /// <param name="request">The call whose reasoning level and fallback chain are set.</param>
    /// <returns>The OpenAI request options carrying both.</returns>
    private static ChatCompletionOptions BuildRawRepresentation(ChatCallRequest request)
    {
        // Start from a fresh OpenAI options bag the adapter will fill with the normal chat params.
        var options = new ChatCompletionOptions();

        // The reasoning level goes out as the top-level "reasoning_effort" string, set only when the step asked for
        // one. The endpoint drops a field it doesn't know without an error, so under any other name the model would
        // silently think at its default. OPENAI001 marks the reasoning-effort API experimental, so the suppression is
        // this narrow.
#pragma warning disable OPENAI001
        if (!string.IsNullOrWhiteSpace(request.ReasoningEffort))
            options.ReasoningEffortLevel = new OpenAI.Chat.ChatReasoningEffortLevel(request.ReasoningEffort);
#pragma warning restore OPENAI001

        // The chain goes on through Patch, the SDK's sanctioned hook for fields it doesn't model; SCME0001 marks it
        // experimental (its shape may change in a later SDK), so the suppression is scoped to this block.
#pragma warning disable SCME0001

        // The fallback chain rides in a "fallbacks" array of model ids, left off entirely when the step has none —
        // an empty array is a claim about routing we have no reason to make.
        if (request.FallbackModels.Count > 0)
            options.Patch.Set("$.fallbacks"u8, JsonSerializer.SerializeToUtf8Bytes(request.FallbackModels));

#pragma warning restore SCME0001

        // Hand the options back to the adapter as this call's raw representation.
        return options;
    }

    /// <summary>
    /// Turns one part of a user message into the content the chat client sends for it.
    /// </summary>
    /// <param name="part">The text or image to send.</param>
    /// <returns>The part as message content.</returns>
    private static AIContent ToContent(ChatPart part) => part switch
    {
        ChatText text => new TextContent(text.Text),
        ChatImage image => new DataContent(image.Data, image.MediaType),
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown chat part."),
    };
}

using System.Net.Mime;
using System.Text.Json;
using MathComps.Infrastructure.Services.Ai;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.Extensions.Logging;

namespace MathComps.Infrastructure.Tests.Ai;

/// <summary>
/// Tests the parts of <see cref="LlmChatCaller"/> that fail silently when dropped or misnamed: the messages and request
/// fields the endpoint reads (the instructions, an image's part, the order of the user message's parts, the reasoning
/// level and the fallback chain), the model read back off the reply, the chain entry its log line names, and how a call
/// the endpoint never answers ends.
/// A fake HTTP transport stands in for the endpoint, so the body is inspected as sent and the reply is canned. A
/// loopback port that never answers stands in for a hung endpoint, behind the caller as the hosts register it.
/// </summary>
public class LlmChatCallerTests
{
    /// <summary>
    /// A reply from a model other than the one asked for, priced and counted the way the endpoint prices and counts
    /// one: cost at the body's top level, beside the standard usage block. It carries the endpoint's request
    /// metadata, whose third attempt served it after the first two failed.
    /// </summary>
    private const string CompletionJson = /*lang=json,strict*/ """
        {
          "id": "chatcmpl-test",
          "object": "chat.completion",
          "created": 1750000000,
          "model": "claude-haiku-4-5",
          "choices": [
            {
              "index": 0,
              "finish_reason": "stop",
              "message": { "role": "assistant", "content": "a reply." }
            }
          ],
          "usage": { "prompt_tokens": 120, "completion_tokens": 30, "total_tokens": 150 },
          "cost": 0.0042,
          "edenai_metadata": {
            "attempt": 3,
            "attempts": [
              { "provider": "google", "model": "google/gemini-3.6-flash", "status": 429 },
              { "provider": "openai", "model": "openai/gpt-5-mini", "status": 502 },
              { "provider": "anthropic", "model": "anthropic/claude-haiku-4-5", "status": 200 }
            ]
          }
        }
        """;

    /// <summary>
    /// A step's fallback chain reaches the wire as a top-level <c>fallbacks</c> array, in order, and its reasoning
    /// level as the top-level <c>reasoning_effort</c> string. The endpoint answers off the primary at its default
    /// effort whether a field is dropped or misnamed, so nothing else would catch either.
    /// </summary>
    [Fact]
    public async Task A_configured_chain_reaches_the_request_body()
    {
        // A call routed to a primary with two backups behind it, thinking hard.
        var request = Request(["openai/gpt-5-mini", "anthropic/claude-haiku-4-5"], reasoningEffort: "high");

        // Send it through the fake transport.
        var (body, _) = await SendAsync(request);

        // The chain rode along as a top-level array, in order.
        var fallbacks = body.GetProperty("fallbacks")
            .EnumerateArray().Select(entry => entry.GetString()).ToList();
        Assert.Equal(["openai/gpt-5-mini", "anthropic/claude-haiku-4-5"], fallbacks);

        // The reasoning level rode along with it, under the name the endpoint reads.
        Assert.Equal("high", body.GetProperty("reasoning_effort").GetString());
    }

    /// <summary>
    /// A step with no chain configured sends no <c>fallbacks</c> field at all, rather than an empty array the endpoint
    /// is free to read as a claim about routing.
    /// </summary>
    [Fact]
    public async Task An_empty_chain_sends_no_fallbacks_field()
    {
        // A call routed to a primary alone.
        var request = Request([], reasoningEffort: "low");

        // Send it through the fake transport.
        var (body, _) = await SendAsync(request);

        // Nothing about fallbacks reached the body.
        Assert.False(body.TryGetProperty("fallbacks", out _));

        // The reasoning level still reached the body.
        Assert.Equal("low", body.GetProperty("reasoning_effort").GetString());
    }

    /// <summary>
    /// The result names the model that answered rather than the one asked for, so a fallback-served call is not filed
    /// under a model that never ran. The billed cost comes off the same reply.
    /// </summary>
    [Fact]
    public async Task The_result_carries_the_model_that_answered()
    {
        // A call routed to a primary the canned reply pointedly does not come from.
        var request = Request(["anthropic/claude-haiku-4-5"], reasoningEffort: "medium");

        // Send it through the fake transport.
        var (_, result) = await SendAsync(request);

        // The reply's own model is what came back, not the request's.
        Assert.Equal("claude-haiku-4-5", result.ServedModel);
        Assert.NotEqual(request.Model, result.ServedModel);

        // The endpoint's price and token counts came off the same reply.
        Assert.Equal(0.0042m, result.Usage.Cost);
        Assert.Equal(120, result.Usage.PromptTokens);
        Assert.Equal(30, result.Usage.CompletionTokens);
    }

    /// <summary>
    /// A usable reply's line names the chain entry the endpoint reports serving it, in its <c>ServedBy</c> value, and
    /// is a warning when that isn't the primary. Alerts read the log for that property and that text. Renaming
    /// either silences them or floods them, and the code still builds. The canned reply's serving route sits at a
    /// different place in each chain.
    /// </summary>
    /// <param name="chain">The model the call routes to, then its fallbacks.</param>
    /// <param name="expected">The text the line names the entry by.</param>
    /// <param name="level">The level the line is logged at.</param>
    [Theory]
    [InlineData(new[] { "anthropic/claude-haiku-4-5" }, "Primary", LogLevel.Information)]
    [InlineData(new[] { "google/gemini-3.6-flash", "anthropic/claude-haiku-4-5", "openai/gpt-5-mini" }, "Fallback",
        LogLevel.Warning)]
    [InlineData(new[] { "google/gemini-3.6-flash", "openai/gpt-5-mini", "anthropic/claude-haiku-4-5" }, "LastFallback",
        LogLevel.Warning)]
    [InlineData(new[] { "google/gemini-3.6-flash", "openai/gpt-5-mini" }, "Unlisted", LogLevel.Warning)]
    public async Task The_answered_line_names_the_chain_entry_that_served(
        string[] chain, string expected, LogLevel level)
    {
        // A logger keeping every line the caller writes.
        var logger = new RecordingLogger<LlmChatCaller>();

        // An endpoint whose reply reports which route served it.
        using var endpoint = new FakeChatEndpoint(CompletionJson, logger);

        // Make a call routed down the chain.
        await endpoint.Caller.CompleteTextAsync(Request(chain[1..], reasoningEffort: "low") with { Model = chain[0] });

        // The line saying which entry answered.
        var answered = Assert.Single(logger.Entries, entry => entry.Values.ContainsKey("ServedBy"));

        // It names the entry by the text the alerts read.
        Assert.Equal(expected, answered.Values["ServedBy"]?.ToString());

        // It is logged at that entry's level.
        Assert.Equal(level, answered.Level);
    }

    /// <summary>
    /// Every request the chat stack sends, as the hosts register it, asks the endpoint to report the route that served
    /// it. A request that doesn't ask gets replies that name no route, so every call logs as unreported and the alert
    /// on the last fallback never fires.
    /// </summary>
    [Fact]
    public async Task A_request_asks_the_endpoint_to_report_its_route()
    {
        // An endpoint that never answers, behind a request timeout far longer than the test.
        await using var endpoint = new SilentChatEndpoint(requestTimeout: TimeSpan.FromMinutes(5));

        // The caller's token, called off once the request is read.
        using var cancellation = new CancellationTokenSource();

        // Make the call under that token.
        var call = endpoint.Caller.CompleteTextAsync(Request([], reasoningEffort: "low"), cancellation.Token);

        // The head of the request as it reached the endpoint.
        var head = await endpoint.FirstRequestHead.WaitAsync(TimeSpan.FromSeconds(10), cancellation.Token);

        // Cancel the call.
        await cancellation.CancelAsync();

        // The call ends as that cancellation.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);

        // The request asked for the report.
        Assert.Contains("x-edenai-metadata: enabled", head, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A call's instructions go out as the system message, ahead of the user message. A call that
    /// loses them still gets a fluent reply, written without the instructions it was given.
    /// </summary>
    [Fact]
    public async Task The_instructions_go_out_as_the_system_message_first()
    {
        // A call carrying instructions and an input.
        var request = Request([], reasoningEffort: "low");

        // Send it through the fake transport.
        var (body, _) = await SendAsync(request);

        // The system message went first, then the user's.
        var messages = body.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["system", "user"], messages.Select(message => message.GetProperty("role").GetString()));

        // The system message carries the instructions.
        Assert.Equal("instructions", messages[0].GetProperty("content").GetString());
    }

    /// <summary>
    /// A call with no system prompt and an image sends one user message holding the text and then the image, as a
    /// base64 data URL in an <c>image_url</c> part. That part's shape is the one the endpoint reads an image from, and
    /// a call that loses it still gets a fluent reply about an image the model never saw.
    /// </summary>
    [Fact]
    public async Task An_image_rides_in_the_user_message_after_its_text()
    {
        // A few bytes standing in for a photo.
        byte[] photo = [0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x02];

        // A call whose instructions ride in the user message, with the photo shown after them.
        var request = Request([], reasoningEffort: "low") with
        {
            SystemPrompt = null,
            UserMessage = new ChatUserMessage(
                [new ChatText("Read this page."), new ChatImage(photo, MediaTypeNames.Image.Jpeg)]),
        };

        // Send it through the fake transport.
        var (body, _) = await SendAsync(request);

        // The one message sent is the user's.
        var message = Assert.Single(body.GetProperty("messages").EnumerateArray());
        Assert.Equal("user", message.GetProperty("role").GetString());

        // The message's content is the text part, then the image part.
        var parts = message.GetProperty("content").EnumerateArray().ToList();
        Assert.Equal(["text", "image_url"], parts.Select(part => part.GetProperty("type").GetString()));

        // The text part carries the instructions as written.
        Assert.Equal("Read this page.", parts[0].GetProperty("text").GetString());

        // The image part carries the photo's bytes as a data URL of its media type.
        Assert.Equal(
            $"data:image/jpeg;base64,{Convert.ToBase64String(photo)}",
            parts[1].GetProperty("image_url").GetProperty("url").GetString());
    }

    /// <summary>
    /// A user message's parts reach the wire in the order the message lists them, so an image sits between the texts
    /// around it. Sent with every text first and every image after, the call still gets a fluent reply, from a model
    /// that can no longer tell which words a drawing came with.
    /// </summary>
    [Fact]
    public async Task The_user_message_parts_keep_their_order()
    {
        // A few bytes standing in for a drawing.
        byte[] drawing = [0xFF, 0xD8, 0xFF, 0xE0, 0x03, 0x04];

        // A call whose user message holds a text, the drawing it came with, then a second text.
        var request = Request([], reasoningEffort: "low") with
        {
            UserMessage = new ChatUserMessage(
            [
                new ChatText("Their message."),
                new ChatImage(drawing, MediaTypeNames.Image.Jpeg),
                new ChatText("The reply to judge."),
            ]),
        };

        // Send it through the fake transport.
        var (body, _) = await SendAsync(request);

        // The user message is the one after the instructions.
        var message = body.GetProperty("messages").EnumerateArray().Last();
        Assert.Equal("user", message.GetProperty("role").GetString());

        // Its content is the text, the image, then the second text.
        var parts = message.GetProperty("content").EnumerateArray().ToList();
        Assert.Equal(["text", "image_url", "text"], parts.Select(part => part.GetProperty("type").GetString()));

        // Each text part carries its own text.
        Assert.Equal("Their message.", parts[0].GetProperty("text").GetString());
        Assert.Equal("The reply to judge.", parts[2].GetProperty("text").GetString());
    }

    /// <summary>
    /// A structured reply holding a NUL character in one of its strings is refused, so a retry draws another. Bound as
    /// it came, the NUL would reach the caller's data, where a text column refuses it long after the model calls were
    /// paid for.
    /// </summary>
    [Fact]
    public async Task A_structured_reply_carrying_a_NUL_character_is_refused()
    {
        // An endpoint whose reply escapes a NUL into its one string field, the way a model writes it.
        using var endpoint = FakeChatEndpoint.Answering(/*lang=json,strict*/ """{"work": "the work\u0000 so far"}""");

        // Make a call binding the reply.
        var call = endpoint.Caller.CompleteAsync<WorkSummary>(Request([], reasoningEffort: "low"));

        // It ends as an unusable reply.
        await Assert.ThrowsAsync<InvalidOperationException>(() => call);
    }

    /// <summary>
    /// A text reply holding a NUL character is refused, so a retry draws another.
    /// </summary>
    [Fact]
    public async Task A_text_reply_carrying_a_NUL_character_is_refused()
    {
        // An endpoint whose reply text holds a NUL.
        using var endpoint = FakeChatEndpoint.Answering("a reply\0 with a NUL in it");

        // Make a call taking the reply as text.
        var call = endpoint.Caller.CompleteTextAsync(Request([], reasoningEffort: "low"));

        // It ends as an unusable reply.
        await Assert.ThrowsAsync<InvalidOperationException>(() => call);
    }

    /// <summary>
    /// A structured reply whose commands carry one backslash binds with the backslashes in place. JSON reads <c>\t</c>,
    /// <c>\b</c>, <c>\f</c> and <c>\r</c> as control characters, so left alone, <c>\times</c> would arrive as a tab and
    /// the letters after it with no error anywhere.
    /// </summary>
    [Fact]
    public async Task A_structured_reply_with_single_backslash_commands_binds_them_whole()
    {
        // An endpoint whose reply writes one command per control escape with a single backslash, as a model does.
        using var endpoint = FakeChatEndpoint.Answering(
            /*lang=json,strict*/ """{"work": "\times, \bar{x}, \frac{1}{2} and \rho"}""");

        // Make a call binding the reply.
        var result = await endpoint.Caller.CompleteAsync<WorkSummary>(Request([], reasoningEffort: "low"));

        // Every command comes back with its backslash.
        Assert.Equal(@"\times, \bar{x}, \frac{1}{2} and \rho", result.Value.Work);
    }

    /// <summary>
    /// A structured reply whose backslashes are already doubled binds unchanged. The second backslash of a doubled
    /// one is not the start of an escape of its own, whatever letter follows it.
    /// </summary>
    [Fact]
    public async Task A_structured_reply_with_doubled_backslashes_binds_unchanged()
    {
        // An endpoint whose reply escapes its backslashes the way JSON asks.
        using var endpoint = FakeChatEndpoint.Answering(/*lang=json,strict*/ """{"work": "a \\times b"}""");

        // Make a call binding the reply.
        var result = await endpoint.Caller.CompleteAsync<WorkSummary>(Request([], reasoningEffort: "low"));

        // One backslash reaches the caller, not two and not a tab.
        Assert.Equal(@"a \times b", result.Value.Work);
    }

    /// <summary>
    /// A line break in a structured reply stays one, since a line break is real text.
    /// </summary>
    [Fact]
    public async Task A_structured_reply_keeps_its_line_breaks()
    {
        // An endpoint whose reply holds a line break.
        using var endpoint = FakeChatEndpoint.Answering(/*lang=json,strict*/ """{"work": "one\ntwo"}""");

        // Make a call binding the reply.
        var result = await endpoint.Caller.CompleteAsync<WorkSummary>(Request([], reasoningEffort: "low"));

        // The line break survives.
        Assert.Equal("one\ntwo", result.Value.Work);
    }

    /// <summary>
    /// A call the endpoint never answers ends as a model timeout once the request timeout runs out, after its one
    /// attempt. Left as a bare cancellation, it would reach whoever waited on it as an unexpected fault. Retried, it
    /// would keep them waiting the whole timeout again.
    /// </summary>
    [Fact]
    public async Task A_call_the_endpoint_never_answers_ends_as_one_model_timeout()
    {
        // An endpoint that never answers, behind a short request timeout.
        await using var endpoint = new SilentChatEndpoint(requestTimeout: TimeSpan.FromMilliseconds(200));

        // Make a call nobody calls off.
        var call = endpoint.Caller.CompleteTextAsync(Request([], reasoningEffort: "low"));

        // It ends as a model timeout.
        await Assert.ThrowsAsync<ModelTimeoutException>(() => call);

        // Wait for the endpoint to take the attempt's connection.
        await endpoint.FirstConnection.WaitAsync(TimeSpan.FromSeconds(10));

        // And it was attempted once, though the caller retries other failures.
        Assert.Equal(1, endpoint.Connections);
    }

    /// <summary>
    /// A call its caller calls off ends as a cancellation, even while the endpoint keeps it waiting. Read as a model
    /// timeout instead, a caller leaving would be logged as though the model had let it down.
    /// </summary>
    [Fact]
    public async Task A_call_its_caller_calls_off_ends_as_a_cancellation()
    {
        // An endpoint that never answers, behind a request timeout far longer than the test.
        await using var endpoint = new SilentChatEndpoint(requestTimeout: TimeSpan.FromMinutes(5));

        // The caller's token, called off shortly after the call goes out.
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        // Make the call under that token.
        var call = endpoint.Caller.CompleteTextAsync(Request([], reasoningEffort: "low"), cancellation.Token);

        // It ends as the cancellation its caller asked for.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// Builds a text-only call with instructions as its system prompt, routed to a fixed primary with the given
    /// chain behind it.
    /// </summary>
    /// <param name="fallbackModels">The backup models to configure behind the primary.</param>
    /// <param name="reasoningEffort">The reasoning-effort level to send.</param>
    /// <returns>The request, ready to send.</returns>
    private static ChatCallRequest Request(IReadOnlyList<string> fallbackModels, string reasoningEffort) =>
        new("test-step", "instructions", new ChatUserMessage("the input"), "google/gemini-3.6-flash", fallbackModels,
            reasoningEffort, MaxOutputTokens: 2048);

    /// <summary>
    /// Runs one call, its reply read as text, through the real caller against an endpoint answering with the canned
    /// reply, handing back both sides of the exchange.
    /// </summary>
    /// <param name="request">The call to send.</param>
    /// <returns>The request body as it went out, and the result the caller read back.</returns>
    private static async Task<(JsonElement Body, ChatCallResult<string> Result)> SendAsync(ChatCallRequest request)
    {
        // The endpoint stand-in, answering with the canned reply.
        using var endpoint = new FakeChatEndpoint(CompletionJson);

        // Make the call.
        var result = await endpoint.Caller.CompleteTextAsync(request);

        // Hand back the one body that went out alongside what the caller made of the reply.
        return (Assert.Single(endpoint.Requests), result);
    }

    /// <summary>
    /// A structured reply with one string field.
    /// </summary>
    /// <param name="Work">A model's summary of a piece of work.</param>
    private sealed record WorkSummary(string Work);
}

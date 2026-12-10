using Microsoft.Extensions.Logging;

namespace MathComps.Infrastructure.Services.Ai;

/// <summary>
/// Runs a single chat completion against the configured chat endpoint. An optional system message and a user
/// message, which can carry images, go in. The reply comes out paired with what the call billed, with transient
/// failures retried. Each call names the model it routes to; the reasoning level is optional per call.
/// A reply comes back either bound to a structured shape or as plain text, and the choice matters for content — see
/// <see cref="CompleteTextAsync"/>.
/// </summary>
public interface ILlmChatCaller
{
    /// <summary>
    /// Sends one completion and binds the reply to <typeparamref name="TResponse"/>, retrying a few times on a
    /// transient failure — a reply that comes back malformed or holding a NUL character counts as one — before
    /// surfacing it. The bound reply comes back paired with the call's billed cost and token usage.
    /// <para>
    /// A command in the reply's text that the model wrote with one backslash before <c>t</c>, <c>b</c>, <c>f</c> or
    /// <c>r</c>, such as <c>\times</c>, comes back whole instead of as a control character. A <c>\n</c> stays a
    /// line break, so <c>\neq</c> loses its command.
    /// </para>
    /// </summary>
    /// <typeparam name="TResponse">The structured shape the reply is bound into.</typeparam>
    /// <param name="request">The call's messages, the model it routes to, and its limits.</param>
    /// <param name="cancellationToken">A token to cancel the call.</param>
    /// <returns>The bound reply together with the call's billed cost and token usage.</returns>
    /// <exception cref="ModelTimeoutException">Thrown when the endpoint doesn't answer in time.</exception>
    Task<ChatCallResult<TResponse>> CompleteAsync<TResponse>(
        ChatCallRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends one completion and takes the reply as the model's own text, retrying a few times on a transient failure —
    /// a reply that comes back blank or holding a NUL character counts as one — before surfacing it. The text comes
    /// back trimmed and paired with the call's billed cost and token usage.
    /// <para>
    /// This is the path for content the model writes backslashes in — LaTeX above all. A structured reply carries its
    /// text as a JSON string, where the model must double every backslash and reliably doesn't: <c>\neq</c> is a legal
    /// JSON escape followed by letters, so it decodes to a newline and the command is gone with no error anywhere.
    /// <see cref="CompleteAsync{TResponse}"/> restores the commands other legal escapes start, never this one, since a
    /// line break is real text. Plain text has no second escape layer, so what the model wrote is what the caller gets.
    /// </para>
    /// </summary>
    /// <param name="request">The call's messages, the model it routes to, and its limits.</param>
    /// <param name="cancellationToken">A token to cancel the call.</param>
    /// <returns>The reply's text together with the call's billed cost and token usage.</returns>
    /// <exception cref="ModelTimeoutException">Thrown when the endpoint doesn't answer in time.</exception>
    Task<ChatCallResult<string>> CompleteTextAsync(
        ChatCallRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when the chat endpoint doesn't answer a call within the request timeout. The call isn't retried, since each
/// retry would wait out the whole timeout again.
/// </summary>
public sealed class ModelTimeoutException()
    : MathCompsException(
        "The model didn't answer in time. Try again.",
        RefusalKind.UpstreamTimeout,
        LogLevel.Warning);

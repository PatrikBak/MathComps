using System.ClientModel.Primitives;

namespace MathComps.Infrastructure.Services.Ai;

/// <summary>
/// A pipeline step asking the chat endpoint to report, on each reply, what it decided while serving the request:
/// every route it tried, and which attempt answered. A request header turns the report on, and the rest of the reply
/// stays as it is.
/// </summary>
internal sealed class RequestMetadataPolicy : PipelinePolicy
{
    /// <summary>
    /// The request header the endpoint reads.
    /// </summary>
    private const string HeaderName = "x-edenai-metadata";

    /// <summary>
    /// The header's value that turns the report on.
    /// </summary>
    private const string Enabled = "enabled";

    /// <inheritdoc/>
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        // Ask for the report
        message.Request.Headers.Set(HeaderName, Enabled);

        // Send the request on
        ProcessNext(message, pipeline, currentIndex);
    }

    /// <inheritdoc/>
    public override ValueTask ProcessAsync(
        PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        // Ask for the report
        message.Request.Headers.Set(HeaderName, Enabled);

        // Send the request on
        return ProcessNextAsync(message, pipeline, currentIndex);
    }
}

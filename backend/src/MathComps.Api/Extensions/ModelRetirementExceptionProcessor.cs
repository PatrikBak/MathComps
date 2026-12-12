using MathComps.Api.Workers;
using Sentry.Extensibility;

namespace MathComps.Api.Extensions;

/// <summary>
/// Groups each <see cref="ModelRetirementException"/> by its model and what the model is heading for. Every one is
/// logged from the same line, so grouped by where it came from they would all fall into one error, and once that error
/// was known a second model going away would raise no new one.
/// </summary>
internal sealed class ModelRetirementExceptionProcessor : SentryEventExceptionProcessor<ModelRetirementException>
{
    /// <inheritdoc/>
    protected override void ProcessException(ModelRetirementException exception, SentryEvent sentryEvent) =>
        // One error per model and per kind of finding, the same one again on every later pass
        sentryEvent.SetFingerprint(
            nameof(ModelRetirementException), exception.Finding.GetType().Name, exception.Finding.ModelId);
}

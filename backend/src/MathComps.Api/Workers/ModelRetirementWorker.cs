using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Services.Ai.Retirement;
using Microsoft.Extensions.Options;

namespace MathComps.Api.Workers;

/// <summary>
/// The background loop checking every model the API's chat steps name against the lists of what is still served, a
/// pass at startup and then every poll interval of its <see cref="ModelRetirementSettings"/>. Each model going away
/// is reported as an error of its own, and so is every pass that fails.
/// </summary>
/// <param name="modelRetirementCheck">The check each pass runs.</param>
/// <param name="logger">The logger the findings and failed passes are reported to.</param>
/// <param name="modelRetirementSettings">How often a pass runs.</param>
/// <param name="examinerSettings">The examiner's steps, each naming its models.</param>
/// <param name="photoReaderSettings">The photo reader's steps, each naming its models.</param>
public sealed class ModelRetirementWorker(
    IModelRetirementCheck modelRetirementCheck,
    ILogger<ModelRetirementWorker> logger,
    IOptions<ModelRetirementSettings> modelRetirementSettings,
    IOptions<ExaminerSettings> examinerSettings,
    IOptions<PhotoReaderSettings> photoReaderSettings)
    : PeriodicWorker(modelRetirementSettings.Value.PollInterval, logger)
{
    /// <inheritdoc/>
    protected override async Task RunPassAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        // One pass, its failure reported
        try
        {
            // Every model the steps name, checked once
            await CheckAsync(now, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Every failed pass as an error, since a failure reported only once would, once resolved, leave the check
            // off with nothing saying so
            logger.LogError(exception, "A pass of {Worker} failed", nameof(ModelRetirementWorker));
        }
    }

    /// <summary>
    /// Checks every model the steps name and reports each one going away.
    /// </summary>
    /// <param name="now">The instant the pass runs at.</param>
    /// <param name="cancellationToken">A token cancelled when the API stops.</param>
    private async Task CheckAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Every chat step the API runs, by its path in the configuration
        var steps = examinerSettings.Value.ChatSteps.Concat(photoReaderSettings.Value.ChatSteps);

        // Each model the steps name, the primary and every fallback alike, with the paths of the steps naming it
        var stepsByModel = steps
            .SelectMany(step => new[] { step.Value.Model }.Concat(step.Value.FallbackModels)
                .Select(model => (Model: model, Step: step.Key)))
            .GroupBy(naming => naming.Model, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                IReadOnlyList<string> (group) => [.. group.Select(naming => naming.Step).Distinct()],
                StringComparer.OrdinalIgnoreCase);

        // The models going away
        var findings = await modelRetirementCheck.FindAsync(stepsByModel.Keys, now, cancellationToken);

        // Each one reported as an error of its own
        foreach (var finding in findings)
            logger.LogError(
                new ModelRetirementException(finding, stepsByModel[finding.ModelId]),
                "A model a chat step names is going away: {ModelId}",
                finding.ModelId);
    }
}

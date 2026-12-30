using System.ComponentModel;
using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Cli.Workflows;
using Microsoft.Extensions.Logging;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Turns a finished workflow run into the files of its run folder, then checks the results.
/// </summary>
/// <param name="renderCheck">The finder of the texts the site can't draw.</param>
/// <param name="logger">The logger the report goes through.</param>
[Description("Write a finished run's results, and check them.")]
public class CollectCommand(IPreGradingRenderCheck renderCheck, ILogger<CollectCommand> logger)
    : RunCommand<WorkflowRunSettings>(logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunAsync(RunFolder run, WorkflowRunSettings settings)
    {
        // The files of every problem of the run, or a refusal
        var slugs = await ResultsCollector.CollectAsync(run, settings.RunId, WorkflowRun.DefaultProjectsFolder);

        // Only what was just written
        return CheckCommand.Report(await RunCheck.CheckAsync(run, slugs, renderCheck), logger);
    }
}

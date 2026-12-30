using System.ComponentModel;
using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Cli.Workflows;
using MathComps.Shared.Extensions;
using Microsoft.Extensions.Logging;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Names the models a run's agents ran on, and everything an agent did but read the files written for it.
/// </summary>
/// <param name="logger">The logger the report goes through.</param>
[Description("Name a run's models, and every call an agent made besides reading what was written for it.")]
public class AuditCommand(ILogger<AuditCommand> logger) : RunCommand<WorkflowRunSettings>(logger)
{
    /// <inheritdoc/>
    protected override async Task<int> RunAsync(RunFolder run, WorkflowRunSettings settings)
    {
        // The run as Claude Code left it
        var workflow = await WorkflowRun.FindAsync(settings.RunId, WorkflowRun.DefaultProjectsFolder);

        // What every agent of it did
        var agents = await workflow.ReadAgentsAsync();

        // No call at all means the transcripts are gone or read wrong, so they prove nothing
        if (agents.All(agent => agent.ToolUses.Count == 0))
            throw new NoToolCallsException(workflow.TranscriptFolder);

        // What the run ran on
        foreach (var sharing in agents.GroupBy(agent => agent.Models.ToJoinedString()))
            logger.LogInformation("{Count} agent(s) on {Models}", sharing.Count(), sharing.Key);

        // Whatever an agent did on its own, past the files written for it
        var strays = agents
            .SelectMany(agent => agent.FindStrays(run.Reading).Select(use => (agent.Id, Use: use)))
            .ToList();

        // Each one by who did it and what it was
        foreach (var (agent, use) in strays)
            logger.LogError("{Agent}: {Tool} {Input}", agent, use.Name, use.Input.GetRawText());

        // Say so when everybody stayed inside
        if (strays.Count == 0)
            logger.LogInformation("No agent opened anything outside the run");

        // A stray fails the audit
        return strays.Count == 0 ? 0 : 1;
    }
}

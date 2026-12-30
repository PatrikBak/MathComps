namespace MathComps.Shared.Cli.Workflows;

/// <summary>
/// No finished workflow run goes by the id.
/// </summary>
/// <param name="runId">The id.</param>
/// <param name="projectsFolder">Where it was looked for.</param>
public sealed class WorkflowRunNotFoundException(string runId, string projectsFolder)
    : Exception($"No finished run {runId} under {projectsFolder}.");

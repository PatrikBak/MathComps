using System.ComponentModel;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// The arguments of a command which reads a finished workflow run.
/// </summary>
public class WorkflowRunSettings : RunSettings
{
    /// <summary>
    /// The workflow run's id.
    /// </summary>
    [CommandArgument(1, "<run-id>")]
    [Description("The workflow run's id. Example: wf_0a1b2c3d-4e5")]
    public required string RunId { get; set; }
}

using System.ComponentModel;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// The arguments of a command on the files of a run.
/// </summary>
public class RunSettings : CommandSettings
{
    /// <summary>
    /// The run's folder.
    /// </summary>
    [CommandArgument(0, "<folder>")]
    [Description("The run's folder.")]
    public required string Folder { get; set; }
}

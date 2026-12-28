using System.ComponentModel;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// The arguments of a command that works on one hosted group.
/// </summary>
public class GroupSettings : CommandSettings
{
    /// <summary>
    /// The group's slug.
    /// </summary>
    [CommandArgument(0, "<group>")]
    [Description("The hosted group's slug. Example: mc-2026-5")]
    public required string Group { get; set; }
}

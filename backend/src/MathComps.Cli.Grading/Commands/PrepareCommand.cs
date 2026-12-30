using System.ComponentModel;
using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Cli;
using MathComps.Shared.Cli.Workflows;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Writes what the agents of a run read, and prints the input the pre-grading workflow is started with.
/// </summary>
/// <param name="logger">The logger the report goes through.</param>
[Description("Write what the agents read, and print the workflow's input.")]
public class PrepareCommand(ILogger<PrepareCommand> logger) : RunCommand<PrepareCommand.Settings>(logger)
{
    /// <summary>
    /// The command arguments.
    /// </summary>
    public class Settings : RunSettings
    {
        /// <summary>
        /// The slugs of the problems to mark; empty for every problem.
        /// </summary>
        [CommandArgument(1, "[problems]")]
        [Description("Problem slugs to limit the run to.")]
        public string[] Problems { get; set; } = [];

        /// <summary>
        /// Whether the run may work from uncommitted files.
        /// </summary>
        [CommandOption("--trial")]
        [Description("Run with uncommitted files. The upload refuses what such a run saves.")]
        public bool Trial { get; set; }
    }

    /// <inheritdoc/>
    protected override async Task<int> RunAsync(RunFolder run, Settings settings)
    {
        // What the export left
        var round = await run.ReadProblemsAsync();

        // The part of it asked for
        var asked = run.Pick(round, settings.Problems);

        // The checkout this build of the tool sits in
        var repositoryRoot = RepoPaths.Resolve();

        // The commit the run works from; uncommitted files are refused now, before anybody waits for agents
        var gitCommit = settings.Trial ? RunCommit.Trial : await RunCommit.ReadAsync(repositoryRoot);

        // Every problem is written, since the reader of a student's whole round opens the ones nobody asked to mark
        await ReadingFolder.WriteAsync(run, round, repositoryRoot);

        // What there is to mark
        var input = PreGradeInput.Of(run.Root, gitCommit, round, asked);

        // Nothing new is no reason to start a run
        if (input.Problems.Count == 0)
        {
            // Say so in place of the input
            logger.LogInformation("Nothing new to mark, so there is nothing to run");

            // No run to start
            return 0;
        }

        // On its own, so it can be copied whole
        Console.WriteLine(WorkflowSeal.Seal(input));

        // Ready to run
        return 0;
    }
}

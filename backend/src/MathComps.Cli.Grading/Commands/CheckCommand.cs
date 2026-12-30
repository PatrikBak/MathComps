using System.ComponentModel;
using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.PreGradings;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Checks the results of a run without the database, as after an edit by hand.
/// </summary>
/// <param name="renderCheck">The finder of the texts the site can't draw.</param>
/// <param name="logger">The logger the report goes through.</param>
[Description("Check a run's results against its exported problems.")]
public class CheckCommand(IPreGradingRenderCheck renderCheck, ILogger<CheckCommand> logger)
    : RunCommand<CheckCommand.Settings>(logger)
{
    /// <summary>
    /// The command arguments.
    /// </summary>
    public class Settings : RunSettings
    {
        /// <summary>
        /// The slugs of the problems to check; empty for every problem with results.
        /// </summary>
        [CommandArgument(1, "[problems]")]
        [Description("Problem slugs to check. Every problem with a results file when none is named.")]
        public string[] Problems { get; set; } = [];
    }

    /// <summary>
    /// Logs what a check found.
    /// </summary>
    /// <param name="problems">The checked problems.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The exit code: a failure where anything is wrong.</returns>
    public static int Report(IReadOnlyList<CheckedProblem> problems, ILogger logger)
    {
        // Every problem gets a line, also a fine one
        foreach (var problem in problems)
        {
            // Fine on one line
            if (problem.Faults.Count == 0)
                logger.LogInformation("{Problem}: fine", problem.Problem);

            // Or each fault under its problem
            else
            {
                // How many there are
                logger.LogError("{Problem}: {Count} wrong", problem.Problem, problem.Faults.Count);

                // And what they are
                foreach (var fault in problem.Faults)
                    logger.LogError("  {Fault}", fault);
            }
        }

        // One fault fails the check
        return problems.All(problem => problem.Faults.Count == 0) ? 0 : 1;
    }

    /// <inheritdoc/>
    protected override async Task<int> RunAsync(RunFolder run, Settings settings) =>
        // Check, then say what was found
        Report(await RunCheck.CheckAsync(run, settings.Problems, renderCheck), logger);
}

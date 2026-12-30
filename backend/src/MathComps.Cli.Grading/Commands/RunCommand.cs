using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Cli.Workflows;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// A command on the files of a run, which says in plain words why it refused.
/// </summary>
/// <typeparam name="TSettings">The command's arguments.</typeparam>
/// <param name="logger">The logger the refusal goes through.</param>
public abstract class RunCommand<TSettings>(ILogger logger) : AsyncCommand<TSettings>
    where TSettings : RunSettings
{
    /// <inheritdoc/>
    public sealed override async Task<int> ExecuteAsync(CommandContext context, TSettings settings)
    {
        try
        {
            // The command's own work
            return await RunAsync(new RunFolder(settings.Folder), settings);
        }
        catch (Exception refusal) when (refusal is RunRefusedException or WorkflowRunNotFoundException)
        {
            // A refusal is for whoever ran the command, so the reason alone, without a stack trace
            logger.LogError("{Refusal}", refusal.Message);

            // Nothing more was done
            return 1;
        }
    }

    /// <summary>
    /// Does the command's work.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="settings">The arguments.</param>
    /// <returns>The exit code.</returns>
    /// <exception cref="RunRefusedException">The command can't go on.</exception>
    /// <exception cref="WorkflowRunNotFoundException">No workflow run goes by the id it was given.</exception>
    protected abstract Task<int> RunAsync(RunFolder run, TSettings settings);
}

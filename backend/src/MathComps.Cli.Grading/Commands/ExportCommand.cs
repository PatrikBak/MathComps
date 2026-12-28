using System.ComponentModel;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Serialization;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Writes one file per problem of a group, with the problem's texts and every finished solution's conversations,
/// and nothing a grader wrote.
/// </summary>
/// <param name="solutions">The reader of the group's solutions.</param>
/// <param name="logger">The logger the written files go through.</param>
[Description("Write one file per problem: its texts and every finished solution's conversations, no grades.")]
public class ExportCommand(IAdminSolutionService solutions, ILogger<ExportCommand> logger)
    : AsyncCommand<ExportCommand.Settings>
{
    /// <summary>
    /// The command arguments.
    /// </summary>
    public class Settings : GroupSettings
    {
        /// <summary>
        /// The run's folder, which the files go under.
        /// </summary>
        [CommandArgument(1, "<folder>")]
        [Description("The run's folder. The files go into its problems/ subfolder.")]
        public required string Folder { get; set; }
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        // The reads, which refuse a slug no graded group goes by.
        try
        {
            // The solutions still being worked on, counted before the export reads, so one whose clock runs out in
            // between is counted or exported, never neither.
            var running = (await solutions.ReadStandingsAsync(settings.Group))
                .SelectMany(problem => problem.Solutions)
                .Count(solution => solution.State == SolutionState.Running);

            // Every problem with its finished solutions.
            var problems = await solutions.ReadProblemsAsync(settings.Group);

            // The folder the problem files go into.
            var folder = Directory.CreateDirectory(Path.Combine(settings.Folder, "problems")).FullName;

            // One file per problem, named by its slug.
            foreach (var problem in problems)
            {
                // Where the problem's file goes.
                var path = Path.Combine(folder, $"{problem.Problem}.json");

                // Write it over whatever an earlier export left.
                await File.WriteAllTextAsync(path, problem.ToJson());

                // Name the file and how much is in it.
                logger.LogInformation("Wrote {Path}: {Count} solution(s)", path, problem.Solutions.Count);
            }

            // Say so, since a later export holds more.
            if (running > 0)
                logger.LogWarning("Left out {Count} solution(s) whose clock is still running", running);

            // Exported.
            return 0;
        }
        // The slug is the caller's to fix.
        catch (HostedGroupNotFoundException exception)
        {
            // Say which slug found nothing.
            logger.LogError("{Refusal}: {Group}", exception.Message, settings.Group);

            // Nothing was exported.
            return 1;
        }
    }
}

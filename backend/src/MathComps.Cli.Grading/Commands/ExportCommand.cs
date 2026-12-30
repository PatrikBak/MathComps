using System.ComponentModel;
using MathComps.Cli.Grading.Runs;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Storage;
using MathComps.Shared.Extensions;
using MathComps.Shared.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Writes one file per problem of a group, with the problem's texts and every finished solution's conversations,
/// and nothing a grader wrote. The pages the students photographed come along.
/// </summary>
/// <param name="solutions">The reader of the group's solutions.</param>
/// <param name="store">The private store the pages are read from, built once there is a page to read.</param>
/// <param name="configuration">The tool's settings.</param>
/// <param name="logger">The logger the written files go through.</param>
[Description("Write one file per problem: its texts and every finished solution's conversations, no grades.")]
public class ExportCommand(
    IAdminSolutionService solutions,
    Lazy<IObjectReader> store,
    IConfiguration configuration,
    ILogger<ExportCommand> logger)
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
        [Description("The run's folder. The files go into its problems/ and photos/ subfolders.")]
        public required string Folder { get; set; }
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        try
        {
            // The solutions still being worked on, counted before the export reads, so one whose clock runs out in
            // between is counted or exported, never neither. A slug no graded group goes by is refused here.
            var running = (await solutions.ReadStandingsAsync(settings.Group))
                .SelectMany(problem => problem.Solutions)
                .Count(solution => solution.State == SolutionState.Running);

            // Every problem with its finished solutions.
            var problems = await solutions.ReadProblemsAsync(settings.Group);

            // Every page photographed with a message of any solution.
            var pages = problems
                .SelectMany(problem => problem.Solutions)
                .SelectMany(solution => solution.Conversations)
                .SelectMany(conversation => conversation.Messages)
                .SelectMany(message => message.Photos)
                .ToList();

            // The pages live in the private store, so its settings are asked for before anything is written.
            var unset = pages.Count == 0 ? [] : R2Settings.UnsetForPrivateBucket(configuration);

            // Any missing one stops the export.
            if (unset.Count > 0)
            {
                // Each missing one by its name, and the two places one can go.
                logger.LogError(
                    "Students photographed {Count} page(s), and these settings are not set: {Settings}. Dev keys go " +
                    "into the user secrets, prod's into backend/scripts/.env.prod as {Variables}.",
                    pages.Count,
                    unset.ToJoinedString(),
                    unset.Select(setting => setting.Replace(":", "__")).ToJoinedString());

                // Nothing was exported.
                return 1;
            }

            // The run's folder.
            var run = new RunFolder(settings.Folder);

            // The pages go first, so no file names one which isn't there.
            var lost = await FetchPagesAsync(run, pages);

            // One file per problem, named by its slug.
            foreach (var problem in problems)
            {
                // Where the problem's file goes.
                var path = Path.Combine(run.Problems, $"{problem.Problem}.json");

                // Write it over whatever an earlier export left.
                await RunFolder.WriteAsync(path, Without(problem, lost).ToJson());

                // Name the file and how much is in it.
                logger.LogInformation("Wrote {Path}: {Count} solution(s)", path, problem.Solutions.Count);
            }

            // Say so, since a later export holds more.
            if (running > 0)
                logger.LogWarning("Left out {Count} solution(s) whose clock is still running", running);

            // A page nobody can look at fails the export.
            return lost.Count == 0 ? 0 : 1;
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

    /// <summary>
    /// Copies the photographed pages out of the private store.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="pages">The pages' names.</param>
    /// <returns>The names of the pages the store holds nothing under.</returns>
    private async Task<IReadOnlySet<string>> FetchPagesAsync(RunFolder run, IReadOnlyList<string> pages)
    {
        // The pages nobody has
        var lost = new HashSet<string>();

        // One page at a time
        foreach (var page in pages)
        {
            // The page's bytes, if the store holds them
            var bytes = await store.Value.ReadBytesAsync(SolutionMessage.PageKey(page), CancellationToken.None);

            // A lost page doesn't stop the rest.
            if (bytes is null)
            {
                // Say which one.
                logger.LogError("The private store has no page {Page}", page);

                // Keep it off the problem files.
                lost.Add(page);

                // On to the next page.
                continue;
            }

            // The folder may not be there yet
            Directory.CreateDirectory(run.Photos);

            // Under the name the problem's file lists
            await File.WriteAllBytesAsync(Path.Combine(run.Photos, page), bytes);
        }

        // What couldn't be fetched
        return lost;
    }

    /// <summary>
    /// Takes pages nobody has off the messages of a problem.
    /// </summary>
    /// <param name="problem">The problem.</param>
    /// <param name="pages">The names of the pages nobody has.</param>
    /// <returns>The problem without them.</returns>
    private static ProblemSolutions Without(ProblemSolutions problem, IReadOnlySet<string> pages) =>
        // Every message of every solution, with the pages which are there
        problem with
        {
            Solutions =
            [
                .. problem.Solutions.Select(solution => solution with
                {
                    Conversations =
                    [
                        .. solution.Conversations.Select(conversation => conversation with
                        {
                            Messages =
                            [
                                .. conversation.Messages.Select(message => message with
                                {
                                    Photos = [.. message.Photos.Where(photo => !pages.Contains(photo))],
                                }),
                            ],
                        }),
                    ],
                }),
            ],
        };
}

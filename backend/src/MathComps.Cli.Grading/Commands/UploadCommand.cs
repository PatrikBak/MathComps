using System.ComponentModel;
using System.Text.Json;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Serialization;
using Microsoft.Extensions.Logging;
using Spectre.Console.Cli;

namespace MathComps.Cli.Grading.Commands;

/// <summary>
/// Uploads the AI graders' results of a run. Unless <see cref="Settings.Write"/> is set this is a dry run: it makes
/// the very same checks and writes and keeps none, so a clean dry run means a clean upload into the database as it
/// stands.
/// </summary>
/// <param name="uploads">The upload itself, dry runs included.</param>
/// <param name="logger">The logger the report goes through.</param>
[Description("Check the AI graders' results of a run, and with --write upload them.")]
public class UploadCommand(IPreGradingUploadService uploads, ILogger<UploadCommand> logger)
    : AsyncCommand<UploadCommand.Settings>
{
    /// <summary>
    /// The command arguments.
    /// </summary>
    public class Settings : GroupSettings
    {
        /// <summary>
        /// The run's folder, whose results are uploaded.
        /// </summary>
        [CommandArgument(1, "<folder>")]
        [Description("The run's folder. The files are read from its results/ subfolder.")]
        public required string Folder { get; set; }

        /// <summary>
        /// The slugs of the problems to upload; empty for every problem with results.
        /// </summary>
        [CommandArgument(2, "[problems]")]
        [Description("Problem slugs to upload. Every problem with a results file when none is named.")]
        public string[] Problems { get; set; } = [];

        /// <summary>
        /// Whether to keep the upload. Without it the run reports what would be written and keeps nothing.
        /// </summary>
        [CommandOption("--write")]
        [Description("Upload for real. Without it, nothing is kept.")]
        public bool Write { get; set; }
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings)
    {
        // Where the run's results are.
        var folder = Path.Combine(settings.Folder, "results");

        // The files to upload: every one, or those of the problems named.
        string[] paths = settings.Problems.Length > 0
            ? [.. settings.Problems.Select(problem => Path.Combine(folder, $"{problem}.json"))]
            : Directory.Exists(folder) ? [.. Directory.GetFiles(folder, "*.json").Order()] : [];

        // A run with nothing to read is a mistake in the command.
        if (paths.Length == 0)
        {
            // Say where nothing was found.
            logger.LogError("No results files in {Folder}", folder);

            // Nothing was uploaded.
            return 1;
        }

        // Each file's results, one file after another; a file with a fault gives none.
        var read = await paths
            .ToAsyncEnumerable()
            .Select(async (string path, CancellationToken _) => await ReadAsync(path))
            .ToListAsync();

        // The results of the files that read.
        List<PreGradingResults> results = [.. read.OfType<PreGradingResults>()];

        // The upload, which refuses a slug no graded group goes by.
        try
        {
            // What became of each problem's results.
            var outcomes = await uploads.UploadAsync(settings.Group, results, dryRun: !settings.Write);

            // Report each.
            foreach (var outcome in outcomes)
                Report(outcome);

            // Whether every file read and nothing was refused.
            var allClean = results.Count == paths.Length && outcomes.All(outcome => outcome is AcceptedUpload);

            // What the run did with the problems that got through.
            var done = settings.Write ? "uploaded" : "passed a dry run, nothing kept. --write uploads them";

            // Say how many, and what became of them.
            logger.LogInformation("{Count} problem(s) {Done}", outcomes.OfType<AcceptedUpload>().Count(), done);

            // Failed where anything was refused.
            return allClean ? 0 : 1;
        }
        // The slug is the caller's to fix.
        catch (HostedGroupNotFoundException exception)
        {
            // Say which slug found nothing.
            logger.LogError("{Refusal}: {Group}", exception.Message, settings.Group);

            // Nothing was uploaded.
            return 1;
        }
    }

    /// <summary>
    /// Reads one results file, logging what is wrong with it.
    /// </summary>
    /// <param name="path">The file, named by its problem's slug.</param>
    /// <returns>The results, or null when the file holds none that can be uploaded.</returns>
    private async Task<PreGradingResults?> ReadAsync(string path)
    {
        // A problem named on the command line may have no file.
        if (!File.Exists(path))
        {
            // Say which file is missing.
            logger.LogError("{Path}: no such file", path);
            return null;
        }

        // The file has to read as results.
        try
        {
            // The file's text, with a \frac or \times whose backslash was left single kept as written.
            var json = (await File.ReadAllTextAsync(path)).DoubleControlEscapes();

            // The results, held to their exact shape.
            var results = json.FromStrictJson<PreGradingResults>();

            // The usual case: the file is named by the problem it holds.
            if (results.Problem == Path.GetFileNameWithoutExtension(path))
                return results;

            // A file under another problem's name would quietly land on that problem.
            logger.LogError("{Path}: holds the results of {Problem}", path, results.Problem);
            return null;
        }
        // The message names the place in the file.
        catch (JsonException exception)
        {
            // Hand it to whoever fixes the file.
            logger.LogError("{Path}: {Fault}", path, exception.Message);
            return null;
        }
    }

    /// <summary>
    /// Logs what became of one problem's results.
    /// </summary>
    /// <param name="outcome">The outcome.</param>
    private void Report(ProblemUpload outcome)
    {
        // Every case of an outcome.
        switch (outcome)
        {
            // Everything against the results
            case RefusedUpload refused:
                // The problem's line.
                logger.LogError("{Problem}: refused", refused.Problem);

                // One line per reason.
                foreach (var refusal in refused.Refusals)
                    logger.LogError("  {Refusal}", refusal.Description);
                break;

            // What is written, or would be
            case AcceptedUpload accepted:
                // The problem's line.
                logger.LogInformation(
                    "{Problem}: {Proposals} of {Solutions} solutions, {Kept} kept as they were",
                    accepted.Problem, accepted.Proposals.Count, accepted.SolutionCount, accepted.Kept.Count);

                // One line per proposal.
                foreach (var proposal in accepted.Proposals)
                    logger.LogInformation(
                        "  {Student}: mark {Mark}, help {Help}, {Remarks} remark(s){NeedsDecision}",
                        NameOf(proposal),
                        proposal.Mark,
                        proposal.Help,
                        proposal.RemarkCount,
                        proposal.NeedsDecision is null ? "" : $", needs your decision: {proposal.NeedsDecision}");

                // One line per solution left as it was.
                foreach (var proposal in accepted.Kept)
                    logger.LogInformation(
                        "  {Student}: keeps its suggestion, a grader has touched it", NameOf(proposal));
                break;

            // A new kind of outcome is a bug here.
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown upload outcome.");
        }
    }

    /// <summary>
    /// Names a proposal's solution in the report.
    /// </summary>
    /// <param name="proposal">The proposal.</param>
    /// <returns>The student's username, or the entry where there is none.</returns>
    private static string NameOf(UploadedProposal proposal) =>
        // The username reads best
        proposal.Student ?? proposal.EntryId.ToString();
}

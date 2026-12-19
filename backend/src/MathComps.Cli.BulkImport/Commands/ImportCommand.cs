using System.ComponentModel;
using System.Globalization;
using MathComps.Cli.BulkImport.Manifest;
using MathComps.Cli.BulkImport.Preflight;
using MathComps.Cli.BulkImport.Validation;
using MathComps.Infrastructure.Services.BulkImport;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Storage;
using Microsoft.Extensions.Logging;
using Spectre.Console;
using Spectre.Console.Cli;

namespace MathComps.Cli.BulkImport.Commands;

/// <summary>
/// Imports draft folders: checks each draft on its own terms (the TS preflight, then its figures, tag slugs and
/// registry links), and hands a clean one to the <see cref="IDraftImportService"/>. A run is a dry run unless
/// <see cref="Settings.Write"/> is set. A dry run makes the very same checks and hand-off, so a clean dry run of a
/// folder is a clean import of it into the database as it stands.
/// </summary>
/// <param name="metadata">The source of the taxonomy backing the registry-link check.</param>
/// <param name="import">The import itself, dry runs included.</param>
/// <param name="logger">The logger the run's lines go through, every folder's report included.</param>
[Description("Check draft folders, and with --write import them: write the rows and upload the figures.")]
public class ImportCommand(
    IMetadataLocalizationService metadata,
    IDraftImportService import,
    ILogger<ImportCommand> logger)
    : AsyncCommand<ImportCommand.Settings>
{
    /// <summary>
    /// The command arguments.
    /// </summary>
    public class Settings : CommandSettings
    {
        /// <summary>
        /// Paths and/or globs selecting the draft folder(s) to import.
        /// </summary>
        [CommandArgument(0, "<folders>")]
        [Description("Draft folder path(s) or glob(s) to import. Example: ./my-draft OR 'data/problems/skmo-2025-*'")]
        public required string[] Folders { get; set; }

        /// <summary>
        /// Whether to keep the import: write the rows and upload the figures. Without it the run reports what the
        /// import would do and keeps nothing.
        /// </summary>
        [CommandOption("--write")]
        [Description("Import for real: write the rows and upload the figures. Without it, nothing is kept.")]
        public bool Write { get; set; }

        /// <summary>
        /// Whether the figures go to prod's bucket rather than the dev one.
        /// </summary>
        [CommandOption("--publish")]
        [Description("Upload the figures to prod's bucket. Needs the prod R2 keys, which the prod scripts load.")]
        public bool Publish { get; set; }

        /// <inheritdoc/>
        /// <remarks>Refuses a run whose R2 keys disagree with <see cref="Publish"/>.</remarks>
        public override ValidationResult Validate() =>
            // Stop before any folder is read when the keys would send the figures to the other bucket.
            PublishKeys.Mismatch(Publish) is { } mismatch
                ? ValidationResult.Error(mismatch)
                : ValidationResult.Success();
    }

    /// <inheritdoc/>
    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings) =>
        // Import or dry-run every matched folder; the runner owns the glob expansion, per-folder header and tally.
        await MultiFolderRunner.RunAsync(
            logger, settings.Folders, okLabel: settings.Write ? "imported" : "passed",
            folder => ImportFolderAsync(folder, dryRun: !settings.Write));

    /// <summary>
    /// Checks then imports a single draft folder, logging its report. Every issue is collected rather than stopping
    /// at the first, and only a draft clean on its own terms is handed to the import.
    /// </summary>
    /// <param name="folder">The draft-folder path to import.</param>
    /// <param name="dryRun">Whether to keep nothing.</param>
    /// <returns>Whether the folder passed, and so was imported unless this was a dry run.</returns>
    private async Task<bool> ImportFolderAsync(string folder, bool dryRun)
    {
        // The draft's manifest, as the preflight reads it.
        var manifest = await PreflightRunner.RunAsync(folder);

        // The draft folder's absolute path.
        var folderPath = Path.GetFullPath(folder);

        // Everything the draft alone can be wrong about.
        var draftIssues = await DraftIssuesAsync(manifest, folderPath);

        // The folder's result, the import run only for a draft clean on its own terms.
        var result = await ImportResult.CheckThenImportAsync(
            draftIssues, () => ImportAsync(manifest, folderPath, dryRun));

        // Log the folder's report.
        ImportReport.Render(logger, manifest.Meta, result, dryRun);

        // The folder passes when nothing blocked it.
        return result.Ok;
    }

    /// <summary>
    /// Hands a draft clean on its own terms to the import.
    /// </summary>
    /// <param name="manifest">The preflight manifest, carrying the taxonomy and every problem's content.</param>
    /// <param name="folderPath">The draft folder's absolute path.</param>
    /// <param name="dryRun">Whether to keep nothing.</param>
    /// <returns>What the import did, or would have done.</returns>
    private async Task<DraftImportOutcome> ImportAsync(DraftManifest manifest, string folderPath, bool dryRun)
    {
        // The folder's taxonomy.
        var meta = manifest.Meta;

        // The folder date is a validated YYYY-MM-DD; parse it for the round.
        var date = DateOnly.ParseExact(meta.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Each problem's full content, in the shape the import writes.
        var problems = manifest.Problems.Select(problem => problem.Content).ToList();

        // What the import did with the draft, or would have done on a dry run.
        return await import.ImportAsync(
            new DraftTarget(meta.CompetitionPath, meta.Season.Year, meta.Organization), date, meta.VisibleSinceUtc,
            problems, folderPath, dryRun);
    }

    /// <summary>
    /// Collects every issue a draft has on its own terms: the preflight's, then any figure that can't be sized, any tag
    /// slug listed twice and, when its taxonomy is usable, any gap in its registry links.
    /// </summary>
    /// <param name="manifest">The preflight manifest.</param>
    /// <param name="folderPath">The draft folder's absolute path.</param>
    /// <returns>Every issue found, unordered.</returns>
    private async Task<List<VerdictError>> DraftIssuesAsync(DraftManifest manifest, string folderPath)
    {
        // Start from the preflight's own issues.
        var issues = new List<VerdictError>(manifest.Verdict.Errors);

        // Every referenced image must size cleanly, the exact read the import performs.
        issues.AddRange(ImageRefValidator.Check(manifest.Problems, folderPath));

        // A tag slug listed twice is worth a warning.
        issues.AddRange(TagSlugValidator.Check(manifest.Problems));

        // Check the draft's registry links, unless an unusable meta has already reported its own error, which the
        // check would only bury under empty-slug noise.
        if (manifest.IsMetadataUsable)
            issues.AddRange(RegistryLinkValidator.Check(await metadata.ReadRegistryAsync(), manifest.Meta));

        // Every issue the draft has on its own.
        return issues;
    }
}

using MathComps.Cli.BulkImport.Manifest;
using MathComps.Domain.Tagging;

namespace MathComps.Cli.BulkImport.Validation;

/// <summary>
/// Flags a tag slug a problem's draft lists more than once. Two spellings of one slug count as one, by the rule the
/// import compares slugs by (<see cref="TagSlug"/>).
/// </summary>
public static class TagSlugValidator
{
    /// <summary>
    /// Checks every problem's tag slugs, warning on each one listed twice. Problems with no <c>tags:</c> key (null)
    /// are skipped, since there is nothing to validate.
    /// </summary>
    /// <param name="problems">The manifest's problems.</param>
    /// <returns>One warning per repeated slug, against the problem's <c>pN.yaml</c>.</returns>
    public static IReadOnlyList<VerdictError> Check(IEnumerable<ManifestProblem> problems) =>
        [.. problems.SelectMany(CheckProblem)];

    /// <summary>
    /// Validates one problem's tag slugs.
    /// </summary>
    /// <param name="problem">The problem to check.</param>
    /// <returns>The slug warnings for this problem.</returns>
    private static IEnumerable<VerdictError> CheckProblem(ManifestProblem problem)
    {
        // No tags key, so nothing to validate (null leaves existing tags untouched).
        if (problem.Tags is not { } tags)
            return [];

        // Every issue for this problem points at its sidecar.
        var file = $"p{problem.Order}.yaml";

        // A slug listed more than once is harmless but worth flagging. Group on the canonical form so two casings of
        // one slug are caught here: the import collapses them to a single row, so the reviewer should know.
        return tags
            .GroupBy(TagSlug.Canonicalize)
            .Where(group => group.Count() > 1)
            .Select(group => Warning(file, $"tag slug '{group.Key}' is listed more than once"));
    }

    /// <summary>
    /// Builds a file-level tag warning against a problem's sidecar.
    /// </summary>
    /// <param name="file">The <c>pN.yaml</c> the warning belongs to.</param>
    /// <param name="message">The human-readable description.</param>
    /// <returns>The warning with rule <c>tags</c>.</returns>
    private static VerdictError Warning(string file, string message) =>
        new(file, Half: null, Line: null, Col: null, "tags", message, VerdictSeverity.Warning);
}

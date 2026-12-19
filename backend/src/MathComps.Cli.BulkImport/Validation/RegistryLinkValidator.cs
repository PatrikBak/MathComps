using MathComps.Cli.BulkImport.Manifest;
using MathComps.Infrastructure.Services.Localization;

namespace MathComps.Cli.BulkImport.Validation;

/// <summary>
/// Turns the registry's link findings into the canonical <see cref="VerdictError"/> shape, so
/// an unregistered or partly-localized competition reads like any other preflight error.
/// </summary>
public static class RegistryLinkValidator
{
    /// <summary>
    /// Runs the registry-link check for a draft's competition and maps every gap to an error-severity issue against
    /// <c>_meta.yaml</c>.
    /// </summary>
    /// <param name="registry">The taxonomy holding the structure and every language's names.</param>
    /// <param name="meta">The draft's folder-level taxonomy.</param>
    /// <returns>
    /// One issue per competition with a registry gap, or an empty list when the competition is fully registered.
    /// </returns>
    public static IReadOnlyList<VerdictError> Check(TaxonomyRegistry registry, ManifestMeta meta) =>
        // Ask the registry for the competition's gaps, and shape each one as a folder-level blocking error. The
        // gap composes its own clause, e.g. "competition 'csmo-a-iii' has no localized name in cs, en".
        [
            .. registry.ValidateTaxonomyRegistration(meta.CompetitionPath)
                .Select(issue => new VerdictError(
                    ManifestMeta.FileName, Half: null, Line: null, Col: null, "registry",
                    $"competition '{issue.Path}' has {issue.Gaps}", VerdictSeverity.Error))
        ];
}

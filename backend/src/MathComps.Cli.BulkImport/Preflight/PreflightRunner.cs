using MathComps.Cli.BulkImport.Manifest;
using MathComps.Shared.Cli;

namespace MathComps.Cli.BulkImport.Preflight;

/// <summary>
/// Shells out to the TS preflight (<c>web/scripts/preflight-draft.ts</c>) in a single Node subprocess and
/// parses its <c>--json</c> manifest. The TS side owns the whole draft-format read; this is the one place the
/// C# CLI crosses over to it.
/// </summary>
public static class PreflightRunner
{
    /// <summary>
    /// Runs <c>npm run draft:preflight -- &lt;folder&gt; --json</c> against a draft folder and returns the parsed
    /// manifest. The preflight always emits a valid manifest, even when it found errors, and the manifest's own
    /// verdict is authoritative.
    /// </summary>
    /// <param name="draftFolder">
    /// Path to the draft folder, relative to the caller's working directory or absolute.
    /// </param>
    /// <returns>A task producing the deserialized draft manifest.</returns>
    public static Task<DraftManifest> RunAsync(string draftFolder) =>
        // The npm script runs with cwd=web/, so hand the preflight an absolute folder path it can resolve.
        WebScript.RunForJsonAsync<DraftManifest>("draft:preflight", [Path.GetFullPath(draftFolder)]);
}

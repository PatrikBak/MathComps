using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Cli;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.RenderCheck;

/// <summary>
/// Implements <see cref="IPreGradingRenderCheck"/> with the site's own markdown pipeline, through the web app's
/// <c>pre-grading:validate</c> script.
/// </summary>
public class WebPreGradingRenderCheck : IPreGradingRenderCheck
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<UnrenderedText>> FindUnrenderedAsync(
        PreGradingResults results, CancellationToken cancellationToken = default)
    {
        // The script reads a file, so the results go into one of their own.
        var path = Path.GetTempFileName();

        // The file lives only while the script reads it.
        try
        {
            // Written in the shape of a results file.
            await File.WriteAllTextAsync(path, results.ToJson(), cancellationToken);

            // What the script finds.
            return await WebScript.RunForJsonAsync<List<UnrenderedText>>("pre-grading:validate", [path]);
        }
        finally
        {
            // The file was only for the script.
            File.Delete(path);
        }
    }
}

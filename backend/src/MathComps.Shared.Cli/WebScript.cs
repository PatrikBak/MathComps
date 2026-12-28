using MathComps.Shared.Diagnostics;
using MathComps.Shared.Serialization;

namespace MathComps.Shared.Cli;

/// <summary>
/// Runs the npm scripts of the repository's web app which answer in JSON.
/// </summary>
public static class WebScript
{
    /// <summary>
    /// Runs one npm script of <c>web/</c> with <c>--json</c> and reads what it wrote to stdout. A script which found
    /// something wrong says so there and exits with a failure, so the exit code is ignored.
    /// </summary>
    /// <typeparam name="T">What the script answers.</typeparam>
    /// <param name="script">The script's name in <c>web/package.json</c>.</param>
    /// <param name="arguments">The script's arguments, <c>--json</c> left out.</param>
    /// <returns>The script's answer.</returns>
    /// <exception cref="InvalidOperationException">The script broke instead of answering.</exception>
    public static async Task<T> RunForJsonAsync<T>(string script, IReadOnlyList<string> arguments)
    {
        // One subprocess; --silent keeps npm's own banner off stdout so it's pure JSON.
        var result = await ProcessRunner.RunAsync(
            "npm",
            ["run", "--silent", script, "--", .. arguments, "--json"],
            RepoPaths.Resolve("web"));

        // The answer is the contract, so try to read it whatever the exit code.
        try
        {
            return result.Stdout.Trim().FromJson<T>();
        }
        catch (Exception exception)
        {
            // Unreadable stdout means the subprocess broke, so surface everything.
            throw new InvalidOperationException(
                $"'npm run {script}' did not answer in JSON (exit {result.ExitCode}).\n" +
                $"--- stdout ---\n{result.Stdout}\n--- stderr ---\n{result.Stderr}",
                exception);
        }
    }
}

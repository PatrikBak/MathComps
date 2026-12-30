using MathComps.Shared.Diagnostics;

namespace MathComps.Shared.Cli;

/// <summary>
/// Asks git about one checkout of a repository.
/// </summary>
public static class GitCheckout
{
    /// <summary>
    /// Reads which files differ from the last commit, untracked ones included.
    /// </summary>
    /// <param name="root">The checkout's root.</param>
    /// <param name="pathspecs">Which files to look at, as git takes them.</param>
    /// <returns>One line per change, as <c>git status --porcelain</c> writes it.</returns>
    public static async Task<IReadOnlyList<string>> ReadChangesAsync(string root, IReadOnlyList<string> pathspecs) =>
        // A line per change, none when everything is committed
        (await RunAsync(root, ["status", "--porcelain", "--", .. pathspecs]))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Reads the commit the checkout stands at.
    /// </summary>
    /// <param name="root">The checkout's root.</param>
    /// <returns>The commit's full hash.</returns>
    public static async Task<string> ReadHeadAsync(string root) =>
        // The hash alone
        (await RunAsync(root, ["rev-parse", "HEAD"])).Trim();

    /// <summary>
    /// Runs one git command in the checkout.
    /// </summary>
    /// <param name="root">The checkout's root.</param>
    /// <param name="arguments">The command and its arguments.</param>
    /// <returns>What git printed.</returns>
    /// <exception cref="InvalidOperationException">Git failed.</exception>
    private static async Task<string> RunAsync(string root, IReadOnlyList<string> arguments)
    {
        // One git call against this checkout
        var result = await ProcessRunner.RunAsync("git", arguments, root);

        // What git printed, or a throw with what it complained about
        return result.ExitCode == 0
            ? result.Stdout
            : throw new InvalidOperationException($"git {arguments[0]} failed: {result.Stderr.Trim()}");
    }
}

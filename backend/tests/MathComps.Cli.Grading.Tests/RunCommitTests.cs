using MathComps.Cli.Grading.Runs;
using MathComps.Shared.Diagnostics;

namespace MathComps.Cli.Grading.Tests;

/// <summary>
/// Tests which commit a run may name, on a repository of its own.
/// </summary>
public sealed class RunCommitTests : IDisposable
{
    /// <summary>
    /// The repository's place on disk.
    /// </summary>
    private readonly RunSandbox _sandbox = new();

    /// <summary>
    /// A run names the commit only while everything which decides how it works is as the commit has it.
    /// </summary>
    [Fact]
    public async Task ReadAsync_names_the_commit_only_while_the_deciding_files_match_it()
    {
        // One file of each kind which decides how a run works, and one which doesn't
        var root = _sandbox.RepositoryRoot;
        var agent = Path.Combine(root, ".claude", "agents", "pre-grade-grader.md");
        var rules = Path.Combine(root, ".claude", "workflows", "pre-grade", "marking.md");
        var tool = Path.Combine(root, "backend", "src", "MathComps.Cli.Grading", "Program.cs");
        var other = Path.Combine(root, "README.md");

        // Each one written, but the rules of marking, which the sandbox laid out already
        foreach (var file in new[] { agent, tool, other })
            await RunFolder.WriteAsync(file, "first\n");

        // A repository with no commit
        await GitAsync("init", "--quiet");

        // The run has no commit to name
        await Assert.ThrowsAsync<UncommittedRunCodeException>(() => RunCommit.ReadAsync(root));

        // Everything committed
        await GitAsync("add", ".");
        await GitAsync("commit", "--quiet", "--message", "Everything");

        // The commit's hash
        var head = await GitAsync("rev-parse", "HEAD");

        // The run names that commit
        Assert.Equal(head, await RunCommit.ReadAsync(root));

        // A file nobody grades by changes nothing
        await File.WriteAllTextAsync(other, "second\n");
        Assert.Equal(head, await RunCommit.ReadAsync(root));

        // An edit to any deciding file keeps the run from naming the commit
        foreach (var deciding in new[] { agent, rules, tool })
        {
            // The text as committed
            var committed = await File.ReadAllTextAsync(deciding);

            // Edited
            await File.WriteAllTextAsync(deciding, "another way\n");

            // The run is refused
            await Assert.ThrowsAsync<UncommittedRunCodeException>(() => RunCommit.ReadAsync(root));

            // And back
            await File.WriteAllTextAsync(deciding, committed);
        }
    }

    /// <inheritdoc/>
    public void Dispose() =>
        // The temporary places
        _sandbox.Dispose();

    /// <summary>
    /// Runs git in the repository under a made-up identity, with this machine's signing and hooks off.
    /// </summary>
    /// <param name="arguments">The command and its arguments.</param>
    /// <returns>What git printed, trimmed.</returns>
    private async Task<string> GitAsync(params string[] arguments)
    {
        // An identity of its own, with no signing and no hooks of this machine
        string[] settings =
        [
            "-c", "user.name=test",
            "-c", "user.email=test@example.test",
            "-c", "commit.gpgsign=false",
            "-c", "core.hooksPath=/dev/null",
        ];

        // The call, which has to work
        var result = await ProcessRunner.RunAsync("git", [.. settings, .. arguments], _sandbox.RepositoryRoot);
        Assert.Equal(0, result.ExitCode);

        // What git printed
        return result.Stdout.Trim();
    }
}

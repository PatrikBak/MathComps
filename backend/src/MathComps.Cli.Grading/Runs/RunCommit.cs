using MathComps.Shared.Cli;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// The commit saved with a run's results, which says how the run worked.
/// </summary>
public static class RunCommit
{
    /// <summary>
    /// What a trial run saves in place of a commit's hash. The upload takes only a hash.
    /// </summary>
    public const string Trial = "trial";

    /// <summary>
    /// The pre-grading agents, workflow and tool, which a run's commit has to describe.
    /// </summary>
    private static readonly string[] _covered =
        [".claude/agents/pre-grade*", ".claude/workflows/pre-grade*", "backend/src/MathComps.Cli.Grading"];

    /// <summary>
    /// Reads the commit a run can name.
    /// </summary>
    /// <param name="repositoryRoot">The checkout the run works from.</param>
    /// <returns>The commit's full hash.</returns>
    /// <exception cref="UncommittedRunCodeException">A covered file differs from the commit.</exception>
    public static async Task<string> ReadAsync(string repositoryRoot)
    {
        // The covered files which differ from the commit
        var changes = await GitCheckout.ReadChangesAsync(repositoryRoot, _covered);

        // No commit would describe a run with a changed file
        if (changes.Count > 0)
            throw new UncommittedRunCodeException(changes);

        // The commit the checkout stands at
        return await GitCheckout.ReadHeadAsync(repositoryRoot);
    }
}

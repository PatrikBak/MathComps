using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Extensions;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// Writes the files the agents open.
/// </summary>
public static class ReadingFolder
{
    /// <summary>
    /// Where the rules of marking lie, from the repository's root.
    /// </summary>
    private static readonly string[] _markingRules = [".claude", "workflows", "pre-grade", "marking.md"];

    /// <summary>
    /// Names the copy of a scheme by what it says, so a run which resumes asks its agents again once it changes.
    /// </summary>
    /// <param name="scheme">The scheme's text.</param>
    /// <returns>The copy's name, without its extension.</returns>
    public static string SchemeName(string scheme)
    {
        // Enough of a hash to tell two schemes apart
        const int digits = 8;

        // The hash of what the scheme says
        var hash = scheme.Trim().ToSha256Hex();

        // The copy goes by the start of the hash
        return $"scheme-{hash[..digits]}";
    }

    /// <summary>
    /// Writes what the agents read about every problem of a run.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="problems">The exported problems.</param>
    /// <param name="repositoryRoot">The checkout whose rules of marking are copied in.</param>
    /// <returns>The writes.</returns>
    /// <exception cref="MissingRunFileException">The rules or a photographed page are missing.</exception>
    public static async Task WriteAsync(
        RunFolder run, IReadOnlyList<ProblemSolutions> problems, string repositoryRoot)
    {
        // How marking works, the same for every problem
        CopyFile(Path.Combine([repositoryRoot, .. _markingRules]), Path.Combine(run.Reading, "marking.md"));

        // Each problem has a folder of its own
        foreach (var problem in problems)
        {
            // Where the problem's files go
            var home = Path.Combine(run.Reading, problem.Problem);

            // The problem itself
            await RunFolder.WriteAsync(Path.Combine(home, "problem.md"), ReadingPages.Problem(problem));

            // The author's hints beside it
            await RunFolder.WriteAsync(Path.Combine(home, "hints.md"), ReadingPages.Hints(problem));

            // The scheme as it stands, where there is one
            if (problem.Scheme is { } scheme)
                await RunFolder.WriteAsync(
                    Path.Combine(home, $"{SchemeName(scheme.Text)}.md"), $"{scheme.Text.Trim()}\n");

            // Each solution's own files
            foreach (var solution in problem.Solutions)
                await WriteSolutionAsync(run, home, solution);
        }
    }

    /// <summary>
    /// Writes one solution's pages and copies the photographed ones beside them.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="home">The problem's folder among the ones the agents read.</param>
    /// <param name="solution">The solution.</param>
    /// <returns>The writes.</returns>
    private static async Task WriteSolutionAsync(RunFolder run, string home, StudentSolution solution)
    {
        // The name the solution's files go by
        var code = SolutionCode.Of(solution.EntryId);

        // The conversations
        await RunFolder.WriteAsync(Path.Combine(home, $"{code}.md"), ReadingPages.Solution(solution));

        // What was already suggested to tell the student
        await RunFolder.WriteAsync(Path.Combine(home, $"{code}-ideas.md"), ReadingPages.Ideas(solution));

        // Every page photographed with a message
        var images = solution.Conversations.SelectMany(conversation =>
            conversation.Messages.SelectMany(message => ReadingPages.Images(solution, conversation, message)));

        // Each image copied under the name the solution's page calls it by
        foreach (var (image, photo) in images)
            CopyFile(Path.Combine(run.Photos, photo), Path.Combine(home, image));
    }

    /// <summary>
    /// Copies one file a run needs.
    /// </summary>
    /// <param name="source">The file.</param>
    /// <param name="target">Where the copy goes.</param>
    /// <exception cref="MissingRunFileException">The file isn't there.</exception>
    private static void CopyFile(string source, string target)
    {
        // A run can't go on without the file
        if (!File.Exists(source))
            throw new MissingRunFileException(source);

        // The folder may not be there yet
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        // Over the copy of an earlier try
        File.Copy(source, target, overwrite: true);
    }
}

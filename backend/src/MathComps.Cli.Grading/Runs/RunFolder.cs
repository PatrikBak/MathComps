using System.Text.Json;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Shared.Io;
using MathComps.Shared.Serialization;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// The folder of one pre-grading run: where each of its files lies.
/// </summary>
/// <param name="folder">The folder, absolute or from the working directory.</param>
public sealed class RunFolder(string folder)
{
    /// <summary>
    /// The folder's absolute path, with no link in it.
    /// </summary>
    public string Root { get; } = FileUtilities.ResolveLinks(folder);

    /// <summary>
    /// The folder of the exported problems, usernames included.
    /// </summary>
    public string Problems => Path.Combine(Root, "problems");

    /// <summary>
    /// The folder of the photographed pages.
    /// </summary>
    public string Photos => Path.Combine(Root, "photos");

    /// <summary>
    /// The folder the agents read from, where a solution goes by its code.
    /// </summary>
    public string Reading => Path.Combine(Root, "reading");

    /// <summary>
    /// The folder of what gets uploaded.
    /// </summary>
    public string Results => Path.Combine(Root, "results");

    /// <summary>
    /// The folder of the reviews, which say how each mark came about.
    /// </summary>
    public string Review => Path.Combine(Root, "review");

    /// <summary>
    /// Reads the exported problems somebody solved, in the order of their slugs.
    /// </summary>
    /// <returns>The problems with at least one solution.</returns>
    /// <exception cref="NoSolutionsException">There is no solution to read.</exception>
    /// <exception cref="UnreadableProblemException">A file holds no problem.</exception>
    /// <exception cref="CodeClashException">Two solutions would go by one short name.</exception>
    public async Task<IReadOnlyList<ProblemSolutions>> ReadProblemsAsync()
    {
        // Every problem file, in the order of the slugs
        var paths = Directory.Exists(Problems)
            ? Directory.GetFiles(Problems, "*.json").Order(StringComparer.Ordinal).ToList()
            : [];

        // Each file's problem, kept when somebody solved it
        var problems = await paths
            .ToAsyncEnumerable()
            .Select(async (string path, CancellationToken _) => await ReadProblemAsync(path))
            .Where(problem => problem.Solutions.Count > 0)
            .ToListAsync();

        // A folder with nothing solved in it is a mistake in the command
        if (problems.Count == 0)
            throw new NoSolutionsException(Problems);

        // Every solution of the run
        var solutions = problems.SelectMany(problem => problem.Solutions).Select(solution => solution.EntryId);

        // The short names more than one entry goes by
        var clashing = solutions
            .Distinct()
            .GroupBy(SolutionCode.Of)
            .Where(sharing => sharing.Count() > 1)
            .Select(sharing => sharing.Key)
            .ToList();

        // Two students under one name would read as one
        if (clashing.Count > 0)
            throw new CodeClashException(clashing);

        // Ready to work with
        return problems;
    }

    /// <summary>
    /// Picks the named problems out of the exported ones.
    /// </summary>
    /// <param name="problems">The exported problems.</param>
    /// <param name="slugs">The slugs asked for; empty for every problem.</param>
    /// <returns>The problems asked for.</returns>
    /// <exception cref="UnknownProblemException">A slug names no problem with solutions.</exception>
    public IReadOnlyList<ProblemSolutions> Pick(
        IReadOnlyList<ProblemSolutions> problems, IReadOnlyList<string> slugs)
    {
        // Nothing named is everything
        if (slugs.Count == 0)
            return problems;

        // The slugs with no solved problem behind them
        var unknown = slugs.Except(problems.Select(problem => problem.Problem)).ToList();

        // A typo, or a problem nobody solved
        if (unknown.Count > 0)
            throw new UnknownProblemException(unknown, Problems);

        // In the order of the files
        return [.. problems.Where(problem => slugs.Contains(problem.Problem))];
    }

    /// <summary>
    /// Writes a text file, making its folder first.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="text">What it says.</param>
    /// <returns>The write.</returns>
    public static async Task WriteAsync(string path, string text)
    {
        // The folder may not be there yet
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // The file, over whatever was there
        await File.WriteAllTextAsync(path, text);
    }

    /// <summary>
    /// Reads one exported problem.
    /// </summary>
    /// <param name="path">The problem's file.</param>
    /// <returns>The problem.</returns>
    /// <exception cref="UnreadableProblemException">The file holds no problem.</exception>
    private static async Task<ProblemSolutions> ReadProblemAsync(string path)
    {
        try
        {
            // The problem the file holds
            return (await File.ReadAllTextAsync(path)).FromJson<ProblemSolutions>();
        }
        catch (JsonException exception)
        {
            // Say which file, and where in it
            throw new UnreadableProblemException(path, exception.Message);
        }
    }
}

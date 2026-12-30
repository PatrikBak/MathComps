using MathComps.Infrastructure.Services.Admin;

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// What the pre-grading workflow is started with.
/// </summary>
/// <remarks>
/// The input is sealed with a checksum of its own JSON, which the workflow's script makes again.
/// </remarks>
/// <param name="Folder">The run's folder.</param>
/// <param name="GitCommit">The commit the run works from, or <see cref="RunCommit.Trial"/>.</param>
/// <param name="Problems">The problems with something new to mark.</param>
/// <param name="Students">
/// Each student with something to mark or mark again, as everything they wrote in the round: a solution's code by its
/// problem's slug.
/// </param>
public sealed record PreGradeInput(
    string Folder,
    string GitCommit,
    IReadOnlyList<PreGradeProblem> Problems,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Students)
{
    /// <summary>
    /// Says what a run has to mark.
    /// </summary>
    /// <param name="folder">The run's folder.</param>
    /// <param name="gitCommit">The commit the run works from.</param>
    /// <param name="round">Every exported problem, which a student's other solutions are found in.</param>
    /// <param name="asked">The problems the run is limited to.</param>
    /// <returns>The input, with no problem in it when nothing is new.</returns>
    public static PreGradeInput Of(
        string folder,
        string gitCommit,
        IReadOnlyList<ProblemSolutions> round,
        IReadOnlyList<ProblemSolutions> asked)
    {
        // A problem with nothing new has nothing to run for
        var due = asked
            .Where(problem => problem.Solutions.Any(solution => StateOf(solution) == SuggestionState.New))
            .ToList();

        // The students with a solution the run may mark
        var marked = due
            .SelectMany(problem => problem.Solutions)
            .Where(solution => StateOf(solution) is SuggestionState.New or SuggestionState.Open)
            .Select(StudentOf)
            .ToHashSet();

        // What each student to be marked wrote, on whichever problem
        var students = round
            .SelectMany(problem => problem.Solutions.Select(solution => (problem.Problem, Solution: solution)))
            .GroupBy(written => StudentOf(written.Solution))
            .Where(student => marked.Contains(student.Key))
            .Select(IReadOnlyDictionary<string, string> (student) => student.ToDictionary(
                written => written.Problem, written => SolutionCode.Of(written.Solution.EntryId)))
            .ToList();

        // The problems as the script reads them
        var problems = due
            .Select(problem => new PreGradeProblem(
                problem.Problem,
                problem.Scheme is { } scheme ? ReadingFolder.SchemeName(scheme.Text) : null,
                [
                    .. problem.Solutions.Select(solution => new PreGradeSolution(
                        SolutionCode.Of(solution.EntryId),
                        ReadingPages.Solution(solution).Length,
                        StateOf(solution))),
                ]))
            .ToList();

        // The whole input
        return new PreGradeInput(folder, gitCommit, problems, students);
    }

    /// <summary>
    /// Says where a solution stands.
    /// </summary>
    /// <param name="solution">The solution.</param>
    /// <returns>Its state.</returns>
    private static SuggestionState StateOf(StudentSolution solution)
    {
        // A first suggestion goes in whether or not a grader has been there
        if (solution.Suggestion is null)
            return SuggestionState.New;

        // A grader's touch keeps a suggestion as it is
        return solution.Touched ? SuggestionState.Kept : SuggestionState.Open;
    }

    /// <summary>
    /// Tells one student from another. One with no username, such as a deleted account, goes by the entry.
    /// </summary>
    /// <param name="solution">A solution of the student's.</param>
    /// <returns>What names the student.</returns>
    private static string StudentOf(StudentSolution solution) =>
        // The username is the same on every category
        solution.Student ?? solution.EntryId.ToString();
}

/// <summary>
/// A problem as the workflow needs it.
/// </summary>
/// <param name="Slug">The problem's slug.</param>
/// <param name="Scheme">The name of the scheme's copy; null while the problem has none, so the run writes one.</param>
/// <param name="Solutions">Every finished solution of the problem.</param>
public sealed record PreGradeProblem(
    string Slug,
    string? Scheme,
    IReadOnlyList<PreGradeSolution> Solutions);

/// <summary>
/// A solution as the workflow needs it.
/// </summary>
/// <param name="Code">The solution's short name.</param>
/// <param name="Length">How many characters the solution's page has.</param>
/// <param name="State">Where the solution stands with the AI's suggestion.</param>
public sealed record PreGradeSolution(string Code, int Length, SuggestionState State);

namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// One problem of a run with what is wrong with its results.
/// </summary>
/// <param name="Problem">The problem's slug.</param>
/// <param name="Faults">Each fault as a line, none for a fine problem.</param>
public sealed record CheckedProblem(string Problem, IReadOnlyList<string> Faults);

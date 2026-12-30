namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// What the pre-grading workflow returns: which agent has the last word on what. The texts themselves are the agents'
/// answers in the run's journal, under the labels named here.
/// </summary>
/// <param name="GitCommit">The commit the run worked from.</param>
/// <param name="Problems">The problems of the run.</param>
/// <param name="Failed">The labels of the agents which never answered.</param>
internal sealed record PreGradeSummary(
    string GitCommit, IReadOnlyList<PreGradedProblem> Problems, IReadOnlyList<string> Failed);

/// <summary>
/// One problem of a finished run.
/// </summary>
/// <param name="Slug">The problem's slug.</param>
/// <param name="Scheme">
/// The name of the scheme's copy the run started with; null when the run wrote the scheme.
/// </param>
/// <param name="Writer">Which agent wrote the scheme; null when the problem had one.</param>
/// <param name="Steps">
/// Each solution the run marked, by its code, with the agents which marked it, the last one with the final word.
/// </param>
/// <param name="Ruling">Which agent answered what was asked of the scheme; null when nothing was.</param>
/// <param name="Feedback">Which agent has the feedback ideas of each marked solution, by its code.</param>
/// <param name="Remarks">The agents which read the examiner's replies.</param>
internal sealed record PreGradedProblem(
    string Slug,
    string? Scheme,
    string? Writer,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Steps,
    string? Ruling,
    IReadOnlyDictionary<string, string> Feedback,
    IReadOnlyList<string> Remarks);

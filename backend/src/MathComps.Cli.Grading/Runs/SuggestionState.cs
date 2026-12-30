namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// Where a solution stands with the AI's suggestion, which decides whether a run marks it.
/// </summary>
public enum SuggestionState
{
    /// <summary>
    /// Nothing is suggested for it yet, so the run marks it.
    /// </summary>
    New,

    /// <summary>
    /// It has a suggestion and no grader has touched it, so it is marked again if the scheme changes.
    /// </summary>
    Open,

    /// <summary>
    /// It has a suggestion and a grader has touched it, so nothing marks it again.
    /// </summary>
    Kept,
}

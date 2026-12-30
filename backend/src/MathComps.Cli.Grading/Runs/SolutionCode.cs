namespace MathComps.Cli.Grading.Runs;

/// <summary>
/// The short name a solution goes by in the files of a run.
/// </summary>
public static class SolutionCode
{
    /// <summary>
    /// Names the solutions of an entry. A student has one code on every problem of a category.
    /// </summary>
    /// <param name="entryId">The entry.</param>
    /// <returns>The end of its id.</returns>
    public static string Of(Guid entryId)
    {
        // The id's start is a timestamp, which two students can share, so its end names the solution
        const int length = 8;

        // The last characters of the id as it is usually written
        return entryId.ToString()[^length..];
    }
}

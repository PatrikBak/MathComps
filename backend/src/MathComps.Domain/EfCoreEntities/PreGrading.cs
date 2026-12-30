namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What the AI made of the solutions to one problem before the graders marked them: the scheme it graded by, and,
/// hanging off it, what it proposes for each solution.
/// </summary>
/// <remarks>
/// A suggestion to graders, never a grade (<see cref="HostedGrade"/>). A problem holds one per grading run, and
/// deleting one drops everything under it.
/// </remarks>
public class PreGrading
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The problem whose solutions were graded.
    /// </summary>
    public required Guid ProblemId { get; set; }

    /// <summary>
    /// Navigation to the problem.
    /// </summary>
    public Problem Problem { get; set; } = null!;

    /// <summary>
    /// The marking scheme the solutions were graded by, markdown with math.
    /// </summary>
    public required string Scheme { get; set; }

    /// <summary>
    /// The full hash of the commit holding the workflow and prompts the grading ran from.
    /// </summary>
    public required string GitCommit { get; set; }

    /// <summary>
    /// When the grading finished.
    /// </summary>
    public required DateTimeOffset FinishedAt { get; set; }
}

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One grader having opened one change of a problem's marking scheme: from the scheme a proposal was made by to the
/// one the problem stood under then. Until they open it there is no row.
/// </summary>
/// <remarks>
/// Each scheme is named by when it took its text, which is when a <see cref="PreGrading"/> run of the problem
/// finished, so the two instants and the problem say which texts differed.
/// </remarks>
public class GradeSchemeSeenMark
{
    /// <summary>
    /// The grader who opened the change.
    /// </summary>
    public required Guid GraderId { get; set; }

    /// <summary>
    /// Navigation to the grader.
    /// </summary>
    public User Grader { get; set; } = null!;

    /// <summary>
    /// The problem whose scheme changed.
    /// </summary>
    public required Guid ProblemId { get; set; }

    /// <summary>
    /// Navigation to the problem.
    /// </summary>
    public Problem Problem { get; set; } = null!;

    /// <summary>
    /// When the scheme the change starts from took its text.
    /// </summary>
    public required DateTimeOffset SchemeSince { get; set; }

    /// <summary>
    /// When the scheme the change leads to took its text.
    /// </summary>
    public required DateTimeOffset NewerSchemeSince { get; set; }
}

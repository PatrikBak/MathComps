namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What one <see cref="GradeProposalPoint"/> says about the solution.
/// </summary>
public enum GradeProposalPointKind
{
    /// <summary>
    /// Points the student earned on their own.
    /// </summary>
    TheirWork,

    /// <summary>
    /// Points that count toward the mark but came from the examiner.
    /// </summary>
    Help,

    /// <summary>
    /// Something the solution lacks, which carries no points.
    /// </summary>
    Missing,
}

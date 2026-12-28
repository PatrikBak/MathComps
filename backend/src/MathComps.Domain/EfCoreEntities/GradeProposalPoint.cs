namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One point of a <see cref="GradeProposal"/>: something the solution holds with what it is worth, or something it
/// lacks.
/// </summary>
public class GradeProposalPoint
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The proposal the point belongs to.
    /// </summary>
    public required Guid ProposalId { get; set; }

    /// <summary>
    /// The point's place among all the points of its proposal, from 0. The kinds share one numbering.
    /// </summary>
    public required int Position { get; set; }

    /// <summary>
    /// What the point says about the solution.
    /// </summary>
    public required GradeProposalPointKind Kind { get; set; }

    /// <summary>
    /// What the point is worth; null exactly on a <see cref="GradeProposalPointKind.Missing"/> one.
    /// </summary>
    public required int? Points { get; set; }

    /// <summary>
    /// What the solution holds or lacks.
    /// </summary>
    public required string Text { get; set; }

    /// <summary>
    /// The messages the point rests on.
    /// </summary>
    public ICollection<GradeProposalPointTurn> Turns { get; } = [];
}

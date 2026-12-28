namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One thing the AI says the examiner got wrong in one of its replies, filed under the kinds reports and notes share.
/// </summary>
public class GradeProposalRemark
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The proposal the remark belongs to.
    /// </summary>
    public required Guid ProposalId { get; set; }

    /// <summary>
    /// The reply the remark is about, always one of the examiner's.
    /// </summary>
    public required Guid TurnId { get; set; }

    /// <summary>
    /// Navigation to the reply.
    /// </summary>
    public DefenseTurn Turn { get; set; } = null!;

    /// <summary>
    /// The way the reply went wrong, never <see cref="DefenseReportCategory.Praise"/>.
    /// </summary>
    public required DefenseReportCategory Category { get; set; }

    /// <summary>
    /// What went wrong.
    /// </summary>
    public required string Text { get; set; }
}

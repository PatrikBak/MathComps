namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One message a <see cref="GradeProposalPoint"/> rests on.
/// </summary>
public class GradeProposalPointTurn
{
    /// <summary>
    /// The point resting on the message.
    /// </summary>
    public required Guid PointId { get; set; }

    /// <summary>
    /// The message, by either side of a conversation.
    /// </summary>
    public required Guid TurnId { get; set; }

    /// <summary>
    /// Navigation to the message.
    /// </summary>
    public DefenseTurn Turn { get; set; } = null!;
}

namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// A student's report on one examiner reply in a <see cref="DefenseSession"/>: praise for it, or every way it went
/// wrong. At most one per reply, revised rather than accumulated when the student reports it again, so it always
/// reads as their current judgement of it.
/// </summary>
/// <remarks>
/// A report never outlives the reply it is against: rewinding past that reply takes the report with it,
/// as does deleting the whole conversation. What is said about a reply is only worth anything beside the reply
/// itself, and a student who drops a reply has dropped what was said about it too.
/// </remarks>
public class DefenseTurnReport
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The session the reported reply was given in.
    /// </summary>
    public required Guid SessionId { get; set; }

    /// <summary>
    /// Navigation to the session.
    /// </summary>
    public DefenseSession Session { get; set; } = null!;

    /// <summary>
    /// The reported reply.
    /// </summary>
    public required Guid TurnId { get; set; }

    /// <summary>
    /// Navigation to the reported reply.
    /// </summary>
    public DefenseTurn Turn { get; set; } = null!;

    /// <summary>
    /// Praise alone, or every way the reply went wrong.
    /// </summary>
    public required List<DefenseReportCategory> Categories { get; set; }

    /// <summary>
    /// The student's own account, or null when they gave none. Required alongside
    /// <see cref="DefenseReportCategory.Other"/>, which says nothing on its own.
    /// </summary>
    public required string? Comment { get; set; }

    /// <summary>
    /// When the reply was first reported.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the report last changed, equal to <see cref="CreatedAt"/> until the student revises it.
    /// </summary>
    public required DateTimeOffset UpdatedAt { get; set; }
}

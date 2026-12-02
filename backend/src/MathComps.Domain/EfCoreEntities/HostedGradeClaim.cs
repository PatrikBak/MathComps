namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// One grader's claim on one sat <see cref="HostedEntry"/>'s grade on one problem of its round, telling the other
/// graders the answer is taken. A grade holds one claim at most, and a claim stops only other claims: anybody can
/// still change the grade.
/// </summary>
/// <remarks>
/// A claim keeps no history. It is gone once its holder lets it go or the grade goes final.
/// </remarks>
public class HostedGradeClaim
{
    /// <summary>
    /// The entry whose grade is claimed.
    /// </summary>
    public required Guid EntryId { get; set; }

    /// <summary>
    /// Navigation to the entry.
    /// </summary>
    public HostedEntry Entry { get; set; } = null!;

    /// <summary>
    /// The problem whose grade is claimed, one of the entry's round.
    /// </summary>
    public required Guid ProblemId { get; set; }

    /// <summary>
    /// Navigation to the problem.
    /// </summary>
    public Problem Problem { get; set; } = null!;

    /// <summary>
    /// The grader holding the claim.
    /// </summary>
    public required Guid GraderId { get; set; }

    /// <summary>
    /// Navigation to the grader.
    /// </summary>
    public User Grader { get; set; } = null!;
}

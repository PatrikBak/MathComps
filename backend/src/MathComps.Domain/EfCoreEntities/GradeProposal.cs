namespace MathComps.Domain.EfCoreEntities;

/// <summary>
/// What the AI proposes to graders for one entry on one problem, the problem being its <see cref="PreGrading"/>'s.
/// </summary>
/// <remarks>
/// The mark and the help it suggests are sums over <see cref="Points"/>.
/// </remarks>
public class GradeProposal
{
    /// <summary>
    /// Primary key (Guid v7).
    /// </summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>
    /// The grading run of the problem this proposal came out of.
    /// </summary>
    public required Guid PreGradingId { get; set; }

    /// <summary>
    /// Navigation to the grading run.
    /// </summary>
    public PreGrading PreGrading { get; set; } = null!;

    /// <summary>
    /// The entry whose solution it is about.
    /// </summary>
    public required Guid EntryId { get; set; }

    /// <summary>
    /// Navigation to the entry.
    /// </summary>
    public HostedEntry Entry { get; set; } = null!;

    /// <summary>
    /// What the solution does and how far it gets.
    /// </summary>
    public required string Summary { get; set; }

    /// <summary>
    /// What the grader has to decide because the AI is not sure, such as which of two marks the work gets; null when
    /// it is sure.
    /// </summary>
    public required string? NeedsDecision { get; set; }

    /// <summary>
    /// What the grader could tell the student; null when there is nothing useful to say.
    /// </summary>
    public required string? FeedbackIdeas { get; set; }

    /// <summary>
    /// What the suggested mark is made of, and what the solution lacks.
    /// </summary>
    public ICollection<GradeProposalPoint> Points { get; } = [];

    /// <summary>
    /// Where the examiner could have done better in the conversations about the solution.
    /// </summary>
    public ICollection<GradeProposalRemark> Remarks { get; } = [];
}

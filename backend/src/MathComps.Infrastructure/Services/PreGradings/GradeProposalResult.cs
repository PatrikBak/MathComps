using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// The grade proposed for one solution.
/// </summary>
/// <param name="EntryId"><inheritdoc cref="GradeProposal.EntryId" path="/summary"/></param>
/// <param name="Summary"><inheritdoc cref="GradeProposal.Summary" path="/summary"/></param>
/// <param name="TheirWork">The points the student earned on their own.</param>
/// <param name="Help">The points that came from the examiner's help.</param>
/// <param name="Missing">What the solution lacks.</param>
/// <param name="Remarks">What the examiner could have done better.</param>
/// <param name="NeedsDecision"><inheritdoc cref="GradeProposal.NeedsDecision" path="/summary"/></param>
/// <param name="FeedbackIdeas"><inheritdoc cref="GradeProposal.FeedbackIdeas" path="/summary"/></param>
public record GradeProposalResult(
    Guid EntryId,
    string Summary,
    IReadOnlyList<GradePointResult> TheirWork,
    IReadOnlyList<GradePointResult> Help,
    IReadOnlyList<GradeMissingResult> Missing,
    IReadOnlyList<GradeRemarkResult> Remarks,
    string? NeedsDecision = null,
    string? FeedbackIdeas = null);

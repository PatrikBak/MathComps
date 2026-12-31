namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// What the AI proposes to graders for one student's solution to one problem. It is never a grade.
/// </summary>
/// <param name="Scheme">The scheme the proposal was made by.</param>
/// <param name="NewerScheme">
/// The scheme the problem stands under now, where its text differs from <paramref name="Scheme"/>; null otherwise.
/// </param>
/// <param name="Mark">
/// The suggested mark: the points of <paramref name="TheirWork"/> and <paramref name="ExaminerHelp"/> added up.
/// </param>
/// <param name="Help">The part of <paramref name="Mark"/> suggested to have come from the examiner.</param>
/// <param name="Summary"><inheritdoc cref="EfCoreEntities.GradeProposal.Summary" path="/summary"/></param>
/// <param name="TheirWork">What the student earned on their own, in the proposal's order.</param>
/// <param name="ExaminerHelp">What counts toward the mark but came from the examiner, in the proposal's order.</param>
/// <param name="Missing">What the solution lacks, in the proposal's order.</param>
/// <param name="NeedsDecision">
/// <inheritdoc cref="EfCoreEntities.GradeProposal.NeedsDecision" path="/summary"/>
/// </param>
/// <param name="FeedbackIdeas">
/// <inheritdoc cref="EfCoreEntities.GradeProposal.FeedbackIdeas" path="/summary"/>
/// </param>
/// <param name="Remarks">Where the examiner could have done better, in the order of the replies.</param>
public record GradeProposalDto(
    GradeSchemeDto Scheme,
    NewerGradeSchemeDto? NewerScheme,
    int Mark,
    int Help,
    string Summary,
    IReadOnlyList<GradeProposalPointDto> TheirWork,
    IReadOnlyList<GradeProposalPointDto> ExaminerHelp,
    IReadOnlyList<GradeProposalMissingDto> Missing,
    string? NeedsDecision,
    string? FeedbackIdeas,
    IReadOnlyList<GradeProposalRemarkDto> Remarks);

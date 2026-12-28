using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// One thing a grade proposal says the examiner got wrong.
/// </summary>
/// <param name="Turn">The reply it is about.</param>
/// <param name="Category"><inheritdoc cref="GradeProposalRemark.Category" path="/summary"/></param>
/// <param name="Text"><inheritdoc cref="GradeProposalRemark.Text" path="/summary"/></param>
public record GradeProposalRemarkDto(GradeProposalTurnDto Turn, DefenseReportCategory Category, string Text);

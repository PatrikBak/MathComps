using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.PreGradings;

/// <summary>
/// What one reply of the examiner could have done better.
/// </summary>
/// <param name="Message">The reply.</param>
/// <param name="Category">The name of the <see cref="DefenseReportCategory"/>.</param>
/// <param name="Text"><inheritdoc cref="GradeProposalRemark.Text" path="/summary"/></param>
public record GradeRemarkResult(MessageReference Message, string Category, string Text);

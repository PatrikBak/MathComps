using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// A request to record how the student judges one examiner reply. The conversation and the reply are both
/// identified by the URL route, so the body carries only the judgement.
/// </summary>
/// <param name="Categories">
/// Praise alone, or every way the reply went wrong; at least one. Nullable because a body sending null arrives as
/// nothing whatever the declaration says, and saying so is what lets it be refused.
/// </param>
/// <param name="Comment">
/// The student's own account; absent when they gave none, which <see cref="DefenseReportCategory.Other"/> doesn't
/// allow.
/// </param>
public record ReportDefenseTurnRequest(
    IReadOnlyList<DefenseReportCategory>? Categories, string? Comment);

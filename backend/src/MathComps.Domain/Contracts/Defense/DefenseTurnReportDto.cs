using MathComps.Domain.EfCoreEntities;

namespace MathComps.Domain.Contracts.Defense;

/// <summary>
/// How a student judged one examiner reply, as returned to the client.
/// </summary>
/// <param name="TurnId">The reported reply's identifier.</param>
/// <param name="Categories"><inheritdoc cref="DefenseTurnReport.Categories" path="/summary"/></param>
/// <param name="Comment">The student's own account, or null when they gave none.</param>
public record DefenseTurnReportDto(
    Guid TurnId, IReadOnlyList<DefenseReportCategory> Categories, string? Comment);

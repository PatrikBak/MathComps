namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// One entrant's grade on a problem named elsewhere.
/// </summary>
/// <param name="UserId">The entrant.</param>
/// <param name="Standing"><inheritdoc cref="GradeStandingDto" path="/summary"/></param>
public record StudentGradeDto(Guid UserId, GradeStandingDto Standing);

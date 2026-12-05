using MathComps.Domain.Contracts.Users;

namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// What the graders last wrote for one entrant's grade on one problem.
/// </summary>
/// <param name="Mark"><inheritdoc cref="EfCoreEntities.HostedGrade.Mark" path="/summary"/></param>
/// <param name="Help"><inheritdoc cref="EfCoreEntities.HostedGrade.Help" path="/summary"/></param>
/// <param name="InternalComment">
/// <inheritdoc cref="EfCoreEntities.HostedGrade.InternalComment" path="/summary"/>
/// </param>
/// <param name="UpdatedAt">When it last changed.</param>
/// <param name="UpdatedBy">The grader who changed it last.</param>
public record GradeDto(
    int? Mark,
    int Help,
    string InternalComment,
    DateTimeOffset UpdatedAt,
    UserIdentityDto UpdatedBy);

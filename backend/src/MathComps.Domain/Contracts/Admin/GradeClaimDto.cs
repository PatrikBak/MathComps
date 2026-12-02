using MathComps.Domain.Contracts.Users;

namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// A grader's claim on one entrant's grade on one problem, telling the other graders the answer is taken.
/// </summary>
/// <param name="Holder"><inheritdoc cref="EfCoreEntities.HostedGradeClaim.GraderId" path="/summary"/></param>
/// <param name="IsOwn">Whether the holder is the grader reading the board.</param>
public record GradeClaimDto(UserIdentityDto Holder, bool IsOwn);

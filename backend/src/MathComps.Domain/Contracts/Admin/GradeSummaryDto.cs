namespace MathComps.Domain.Contracts.Admin;

/// <summary>
/// One entrant on one problem as the board lists them: the conversations they held about it, and their grade.
/// </summary>
/// <param name="UserId">The entrant.</param>
/// <param name="ProblemId">The problem.</param>
/// <param name="ConversationCount">
/// How many conversations <see cref="StudentGradingDto.CountingConversationIds"/> holds for the entrant on the problem.
/// </param>
/// <param name="Cell"><inheritdoc cref="GradeCellDto" path="/summary"/></param>
public record GradeSummaryDto(Guid UserId, Guid ProblemId, int ConversationCount, GradeCellDto Cell);

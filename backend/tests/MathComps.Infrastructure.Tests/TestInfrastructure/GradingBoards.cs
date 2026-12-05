using MathComps.Domain.Contracts.Admin;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// Reads what a test wants off a grading board.
/// </summary>
public static class GradingBoards
{
    /// <summary>
    /// Finds one entrant's grade on one problem on a board.
    /// </summary>
    /// <param name="board">The board to read.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="problemId">The problem.</param>
    /// <returns>The grade as the board lists it.</returns>
    public static GradeSummaryDto GradeOf(GradingBoardDto board, Guid userId, Guid problemId) =>
        // The one summary for the pair, whichever competition lists it
        board.Competitions
            .SelectMany(competition => competition.Grades)
            .Single(summary => summary.UserId == userId && summary.ProblemId == problemId);
}

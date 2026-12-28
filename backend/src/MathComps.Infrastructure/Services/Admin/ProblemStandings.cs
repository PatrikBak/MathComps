namespace MathComps.Infrastructure.Services.Admin;

/// <summary>
/// Where the solutions of one problem stand.
/// </summary>
/// <param name="Problem"><inheritdoc cref="Domain.EfCoreEntities.Problem.Slug" path="/summary"/></param>
/// <param name="Solutions">The problem's solutions, by username.</param>
public sealed record ProblemStandings(string Problem, IReadOnlyList<SolutionStanding> Solutions);

/// <summary>
/// Where one solution stands. It carries no mark.
/// </summary>
/// <param name="EntryId"><inheritdoc cref="StudentSolution" path="/param[@name='EntryId']"/></param>
/// <param name="Student"><inheritdoc cref="StudentSolution" path="/param[@name='Student']"/></param>
/// <param name="State">How far the solution has got.</param>
/// <param name="HasProposal">Whether it has a grade proposal.</param>
public sealed record SolutionStanding(Guid EntryId, string? Student, SolutionState State, bool HasProposal);

/// <summary>
/// How far a solution has got on its way to a final grade.
/// </summary>
public enum SolutionState
{
    /// <summary>
    /// The entry's clock is still running, whatever a grader has written already.
    /// </summary>
    Running,

    /// <summary>
    /// The clock has stopped and no grader has given a mark.
    /// </summary>
    Finished,

    /// <summary>
    /// A grader has given a mark that is not final yet.
    /// </summary>
    Marked,

    /// <summary>
    /// The grade is final.
    /// </summary>
    Final,
}

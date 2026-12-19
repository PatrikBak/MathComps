namespace MathComps.Domain.Contracts.Competitions;

/// <summary>
/// What the finished groups of one school year left behind: who talked their problems through with Mathilda, and
/// how many problems they talked through.
/// </summary>
/// <param name="StartYear">The calendar year the school year starts in.</param>
/// <param name="Students">
/// The students who held a conversation about a problem inside a graded entry, in any finished group of the year,
/// each counted once however many groups they sat.
/// </param>
/// <param name="Solutions">
/// The problems students wrote about inside a graded entry, counted once per student and problem: every result cell
/// of the year's finished groups that shows a conversation behind it, marked or not.
/// </param>
public record SchoolYearStatsDto(int StartYear, int Students, int Solutions);

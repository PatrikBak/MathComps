using MathComps.Domain.EfCoreEntities;

namespace MathComps.Infrastructure.Services.ResultsMails;

/// <summary>
/// An entry its graders are done with: every problem the student wrote about carries a final grade. It carries what
/// the mail about it is written from.
/// </summary>
/// <param name="Email">The student's address.</param>
/// <param name="CountryCode"><inheritdoc cref="User.CountryCode" path="/summary"/></param>
/// <param name="Username"><inheritdoc cref="User.Username" path="/summary"/></param>
/// <param name="CompetitionPath">The path of the competition the round ran under.</param>
/// <param name="SeasonStartYear"><inheritdoc cref="Season.StartYear" path="/summary"/></param>
/// <param name="Total">The student's total, as the results count it.</param>
/// <param name="ClosesAt">
/// When the round's group closes. Only a group that closes is graded, so a completed entry always has one.
/// </param>
public sealed record CompletedEntry(
    string Email,
    string? CountryCode,
    string? Username,
    string CompetitionPath,
    int SeasonStartYear,
    decimal Total,
    DateTimeOffset ClosesAt);

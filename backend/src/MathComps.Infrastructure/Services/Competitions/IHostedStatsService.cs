using MathComps.Domain.Contracts.Competitions;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// Reads what the finished competitions the site hosts itself left behind all together, which no single
/// competition's results say.
/// </summary>
public interface IHostedStatsService
{
    /// <summary>
    /// Reads, a school year at a time, who talked problems through with Mathilda in the finished groups and how many
    /// problems they talked through, and which finished groups are still being marked. Counted as the competitions'
    /// own results count it: only the entries somebody grades, and only what a student wrote inside their own
    /// window. Open to anybody, as the results of a finished group are.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the work.</param>
    /// <returns>The stats, with the newest school year first.</returns>
    Task<HostedStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}

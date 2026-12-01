using MathComps.Infrastructure.Options;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// The window after a sat entry ends in which its student may still comment on their own solutions, by the grace
/// the hosted competitions run on.
/// </summary>
public interface IHostedNoteWindow
{
    /// <inheritdoc cref="HostedNoteWindowOptions.GraceMinutes" path="/summary"/>
    int GraceMinutes { get; }

    /// <inheritdoc cref="HostedEntryRules.NotesCloseAt" path="/summary"/>
    /// <param name="endedAt"><inheritdoc cref="HostedEntryRules.EndedAt" path="/summary"/></param>
    /// <returns>The instant the grace runs out.</returns>
    DateTimeOffset ClosesAt(DateTimeOffset endedAt);
}

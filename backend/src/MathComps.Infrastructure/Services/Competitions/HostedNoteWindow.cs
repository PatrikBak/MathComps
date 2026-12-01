using MathComps.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// Implements <see cref="IHostedNoteWindow"/> from its options, read once, since they do not change after startup.
/// </summary>
/// <param name="hostedNoteWindowOptions">How long the window stays open.</param>
public class HostedNoteWindow(IOptions<HostedNoteWindowOptions> hostedNoteWindowOptions) : IHostedNoteWindow
{
    /// <inheritdoc/>
    public int GraceMinutes { get; } = hostedNoteWindowOptions.Value.GraceMinutes;

    /// <inheritdoc/>
    public DateTimeOffset ClosesAt(DateTimeOffset endedAt) =>
        // When the notes close, at the window's grace
        HostedEntryRules.NotesCloseAt(endedAt, GraceMinutes);
}

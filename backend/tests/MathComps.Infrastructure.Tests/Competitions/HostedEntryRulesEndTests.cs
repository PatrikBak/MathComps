using MathComps.Infrastructure.Services.Competitions;

namespace MathComps.Infrastructure.Tests.Competitions;

/// <summary>
/// Tests <see cref="HostedEntryRules.EndedAt"/> and <see cref="HostedEntryRules.HasEnded"/>: a sat entry stops
/// counting at whichever comes first, the student handing it in or the clock running out, and only a clock still
/// running keeps an entry going.
/// </summary>
public class HostedEntryRulesEndTests
{
    /// <summary>
    /// When every clock below started.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 14, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// How long the clock runs in these cases, in minutes.
    /// </summary>
    private const int ClockMinutes = 90;

    /// <summary>
    /// With no hand-in, the clock is what ends the entry.
    /// </summary>
    [Fact]
    public void An_entry_nobody_handed_in_ends_with_its_clock()
    {
        // Ask about an entry never closed by the student
        var endedAt = HostedEntryRules.EndedAt(_startedAt, finishedAt: null, ClockMinutes);

        // It ran the whole clock
        Assert.Equal(_startedAt.AddMinutes(ClockMinutes), endedAt);
    }

    /// <summary>
    /// A hand-in ahead of the clock ends the entry there, whatever was left on it.
    /// </summary>
    [Fact]
    public void An_early_hand_in_ends_the_entry()
    {
        // Ask about an entry handed in half an hour into the clock
        var endedAt = HostedEntryRules.EndedAt(_startedAt, _startedAt.AddMinutes(30), ClockMinutes);

        // It stopped at the hand-in
        Assert.Equal(_startedAt.AddMinutes(30), endedAt);
    }

    /// <summary>
    /// Closing an entry after its clock ran out changes nothing, the clock having ended it already.
    /// </summary>
    [Fact]
    public void A_hand_in_after_the_clock_leaves_the_clock_as_the_end()
    {
        // Ask about an entry closed ten minutes after its clock ran out
        var endedAt = HostedEntryRules.EndedAt(
            _startedAt, _startedAt.AddMinutes(ClockMinutes + 10), ClockMinutes);

        // The clock still says where it stopped
        Assert.Equal(_startedAt.AddMinutes(ClockMinutes), endedAt);
    }

    /// <summary>
    /// Handing in ends the entry outright, whatever is left on the clock.
    /// </summary>
    [Fact]
    public void A_handed_in_entry_has_ended()
    {
        // Ask about a student ten minutes into the clock who closed the entry a moment ago
        var hasEnded = HostedEntryRules.HasEnded(
            _startedAt, _startedAt.AddMinutes(9), ClockMinutes, _startedAt.AddMinutes(10));

        // They chose to stop
        Assert.True(hasEnded);
    }

    /// <summary>
    /// An entry given up for the problems never ran a clock, so nothing of it is left running.
    /// </summary>
    [Fact]
    public void A_given_up_entry_has_ended()
    {
        // Ask about a forfeit, which carries no start, its clock never having run
        var hasEnded = HostedEntryRules.HasEnded(startedAt: null, finishedAt: null, ClockMinutes, _startedAt);

        // Nothing of it is left running
        Assert.True(hasEnded);
    }

    /// <summary>
    /// An entry with nothing handed in ends the instant its clock runs out, and not a second before.
    /// </summary>
    [Fact]
    public void An_entry_ends_the_instant_its_clock_runs_out()
    {
        // Ask about the clock with one second left on it
        var aSecondLeft = HostedEntryRules.HasEnded(
            _startedAt, finishedAt: null, ClockMinutes, _startedAt.AddMinutes(ClockMinutes).AddSeconds(-1));

        // And about the same clock exactly spent
        var exactlySpent = HostedEntryRules.HasEnded(
            _startedAt, finishedAt: null, ClockMinutes, _startedAt.AddMinutes(ClockMinutes));

        // The boundary falls between them
        Assert.False(aSecondLeft);
        Assert.True(exactlySpent);
    }
}

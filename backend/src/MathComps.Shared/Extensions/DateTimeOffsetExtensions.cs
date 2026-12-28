using System.Globalization;

namespace MathComps.Shared.Extensions;
/// <summary>
/// Provides extension methods for <see cref="DateTimeOffset"/>.
/// </summary>
public static class DateTimeOffsetExtensions
{
    /// <summary>
    /// Drops whatever an instant carries below a whole microsecond, the resolution most stores keep a timestamp
    /// at. A value handed on at a finer resolution than it will be kept at is one no read of it gives back.
    /// </summary>
    /// <param name="instant">The instant to truncate.</param>
    /// <returns>The instant at whole microseconds.</returns>
    public static DateTimeOffset TruncateToMicroseconds(this DateTimeOffset instant) =>
        // A tick is a tenth of a microsecond, so the remainder is everything below one
        instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerMicrosecond));

    /// <summary>
    /// Drops whatever an instant carries below a whole millisecond.
    /// </summary>
    /// <param name="instant">The instant to truncate.</param>
    /// <returns>The instant at whole milliseconds.</returns>
    public static DateTimeOffset TruncateToMilliseconds(this DateTimeOffset instant) =>
        // The remainder is everything below a whole millisecond
        instant.AddTicks(-(instant.Ticks % TimeSpan.TicksPerMillisecond));

    /// <summary>
    /// Writes an instant to the minute in UTC, the same text on every machine.
    /// </summary>
    /// <param name="instant">The instant.</param>
    /// <returns>The instant as text.</returns>
    public static string ToUtcMinute(this DateTimeOffset instant) =>
        // To the minute, the zone named
        instant.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads the day an instant falls on where a time zone's clocks are.
    /// </summary>
    /// <param name="instant">The instant.</param>
    /// <param name="zone">The time zone.</param>
    /// <returns>The day.</returns>
    public static DateOnly DateIn(this DateTimeOffset instant, TimeZoneInfo zone) =>
        // The zone's own clock at the instant, its day
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
}

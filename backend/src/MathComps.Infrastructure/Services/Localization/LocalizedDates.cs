using System.Globalization;
using MathComps.Domain.Localization;

namespace MathComps.Infrastructure.Services.Localization;

/// <summary>
/// How a language writes a day.
/// </summary>
internal static class LocalizedDates
{
    /// <param name="date">The day.</param>
    extension(DateOnly date)
    {
        /// <summary>
        /// Writes the day without its year, the way the language writes one.
        /// </summary>
        /// <param name="language">The language.</param>
        /// <returns>The day as text.</returns>
        public string DayAndMonth(Language language) => language switch
        {
            // Slovak and Czech: the day and the month as numbers, each followed by a dot
            Language.SK or Language.CS => $"{date.Day}. {date.Month}.",

            // English: the day, then the month by name, which a number would leave open to an American reading
            Language.EN => date.ToString("d MMMM", CultureInfo.GetCultureInfo("en")),

            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown language")
        };
    }
}

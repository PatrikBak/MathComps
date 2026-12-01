using MathComps.Domain.Localization;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// Theory rows that run a test in every language the site is read in.
/// </summary>
internal static class LanguageTheories
{
    /// <summary>
    /// Pairs every member of an enum of cases with every language.
    /// </summary>
    /// <typeparam name="TCase">The enum naming the cases.</typeparam>
    /// <returns>A row per case and language.</returns>
    public static TheoryData<TCase, Language> EveryCaseInEveryLanguage<TCase>() where TCase : struct, Enum
    {
        // The rows, filled below
        var rows = new TheoryData<TCase, Language>();

        // Each case paired with each language
        foreach (var testCase in Enum.GetValues<TCase>())
            foreach (var language in Enum.GetValues<Language>())
                rows.Add(testCase, language);

        // Every pair
        return rows;
    }
}

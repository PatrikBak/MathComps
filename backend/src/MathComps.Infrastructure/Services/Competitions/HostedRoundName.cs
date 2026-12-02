using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Services.Localization;

namespace MathComps.Infrastructure.Services.Competitions;

/// <summary>
/// What a hosted round is called in one language: its competition, the level it ran at where it has one, and its
/// school year.
/// </summary>
/// <param name="CompetitionName">The competition's short name.</param>
/// <param name="CategoryName">
/// The name of the level the competition ran at, or null for a group's sole competition, which runs at none.
/// </param>
/// <param name="SeasonStartYear"><inheritdoc cref="Season.StartYear" path="/summary"/></param>
public sealed record HostedRoundName(string CompetitionName, string? CategoryName, int SeasonStartYear)
{
    /// <summary>
    /// Reads what a round is called in one language from the names the taxonomy gives its nodes.
    /// </summary>
    /// <param name="localization">The names the taxonomy gives the nodes.</param>
    /// <param name="language">The language to name the round in.</param>
    /// <param name="competitionPath">The path of the competition the round ran under.</param>
    /// <param name="seasonStartYear"><inheritdoc cref="Season.StartYear" path="/summary"/></param>
    /// <returns>The round's name.</returns>
    public static HostedRoundName Of(
        IMetadataLocalizationService localization,
        Language language,
        string competitionPath,
        int seasonStartYear) =>
        // The competition, its level where it runs at one, which is the node one below the root on its path, and
        // the season
        new(
            localization.GetNodeShortName(language, competitionPath),
            HostedTaxonomy.CategoryOf(competitionPath) is null
                ? null
                : localization.GetNodeShortName(language, CompetitionTree.Descend(competitionPath).ElementAt(1).Path),
            seasonStartYear);

    /// <summary>
    /// Writes the name out as one phrase: the competition, then its level where it has one and its school year.
    /// </summary>
    /// <param name="language">The language the names are in.</param>
    /// <returns>The phrase.</returns>
    public string InWords(Language language)
    {
        // The phrase's patterns in the language
        var copy = new LocalizedCopy(language, "hostedRoundName");

        // The school year by the two calendar years it spans, the second shortened to its last two digits
        var season = $"{SeasonStartYear}/{(SeasonStartYear + 1) % 100:D2}";

        // A competition at a level, named with it, or a group's sole competition, with no level to name
        return CategoryName is { } category
            ? copy.Format("atLevel", new { competition = CompetitionName, category, season })
            : copy.Format("atNoLevel", new { competition = CompetitionName, season });
    }
}

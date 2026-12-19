using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Services.Competitions;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// Names the nodes a test declares groups on, the way a manifest does.
/// </summary>
public static class HostedNames
{
    /// <summary>
    /// Builds the rows naming a node in every language, each by its path with the language ahead of it, so no two
    /// nodes share a URL name and a node's names read back as the node they were written for. None carries a
    /// description.
    /// </summary>
    /// <param name="competitionPath">The node's path.</param>
    /// <returns>One row per language, a new instance each time it is enumerated.</returns>
    public static IEnumerable<CompetitionText> Texts(string competitionPath) =>
        // A row for each language, named after the node and the language
        Enum.GetValues<Language>().Select(language => new CompetitionText
        {
            CompetitionPath = competitionPath,
            Language = language,
            ShortName = $"{language} {competitionPath}",
            FullName = $"{language} {competitionPath} in full",
            UrlSlug = $"{language.ToString().ToLowerInvariant()}-{competitionPath.Replace('_', '-')}",
        });

    /// <summary>
    /// Names a node in every language the way <see cref="Texts"/> does, as a manifest carries them.
    /// </summary>
    /// <param name="competitionPath">The node's path.</param>
    /// <returns>
    /// The names in each language, with a description for a node under the special competitions, which have to say
    /// what they are.
    /// </returns>
    public static IReadOnlyDictionary<Language, LocalizedNode> For(string competitionPath) =>
        Texts(competitionPath).ToDictionary(
            text => text.Language,
            text => new LocalizedNode(
                text.ShortName,
                text.FullName,
                text.UrlSlug,

                // Only a node under the special competitions has to say what it is
                TaxonomySlugs.IsAtOrUnder(competitionPath, HostedTaxonomy.SpecialPath)
                    ? $"{text.Language} describes {competitionPath}"
                    : null));

    /// <summary>
    /// Names one round of a manifest, its node named by <see cref="For"/>.
    /// </summary>
    /// <param name="competitionPath">The path of the node the round hangs off.</param>
    /// <param name="seasonYear">The calendar year the round's season starts in.</param>
    /// <returns>The round.</returns>
    public static HostedGroupRoundRef Round(string competitionPath, int seasonYear) =>
        new(competitionPath, seasonYear, For(competitionPath));
}

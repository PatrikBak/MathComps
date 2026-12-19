using System.Collections.Immutable;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Resources;
using MathComps.Shared.Extensions;

namespace MathComps.Domain.Taxonomy;

/// <summary>
/// One competition on a named path, that the registry doesn't back as somewhere problems can land. Each of these
/// gaps is blocking: the competition has no place in the taxonomy, it is missing a localized name in one or more
/// languages, or, for the competition the path ends at, it carries a generation below it and so is a container
/// rather than a sitting. A competition needs a place and a name in every language to render in production.
/// </summary>
/// <param name="Path"><inheritdoc cref="Competition.Path" path="/summary"/></param>
/// <param name="NotPlaced">True when the taxonomy gives the competition no place: the structure file does not list
/// it, and it is not a registered node directly under a container the structure file leaves to the database.</param>
/// <param name="MissingLocales">Languages in which the competition has no localized name.</param>
/// <param name="CarriesNestedCompetitions">True when this competition is the one the path ends at and the
/// registry gives it competitions below it, which are the ones that were supposed to be picked from.</param>
public record TaxonomyRegistryIssue(
    string Path,
    bool NotPlaced,
    ImmutableArray<Language> MissingLocales,
    bool CarriesNestedCompetitions)
{
    /// <summary>
    /// The gaps this competition has, in one readable clause. A competition can carry several at once, so they
    /// are joined rather than picked between.
    /// </summary>
    public string Gaps
    {
        get
        {
            // Whichever gaps this competition has.
            var gaps = new List<string>();

            // Nothing in the taxonomy places it.
            if (NotPlaced)
                gaps.Add(
                    $"no place in the taxonomy (not in {ResourcePaths.SharedMetadataFileName}, "
                    + "and no container in it leaves it to the database)");

            // Some languages carry no localized name for it.
            if (MissingLocales.Length > 0)
            {
                var locales = MissingLocales.Select(language => language.ToString().ToLowerInvariant());
                gaps.Add($"no localized name in {locales.ToJoinedString()}");
            }

            // It is registered, but as a container rather than a sitting anything may name.
            if (CarriesNestedCompetitions)
                gaps.Add("competitions nested below it, so one of those is named instead");

            // The whole account of what it is short of.
            return gaps.ToJoinedString("; ");
        }
    }
}

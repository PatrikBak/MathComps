using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;

namespace MathComps.Domain.Tests;

/// <summary>
/// Tests the clause a registry gap renders as. Everything that refuses an unregistered competition, the draft
/// preflight and the group declaration alike, quotes it verbatim, so it is the sentence an author acts on. The gap
/// detection itself lives in the taxonomy registry, which is tested against the real resources.
/// </summary>
public class TaxonomyRegistryIssueTests
{
    /// <summary>
    /// A competition the taxonomy gives no place says so, naming the file that lists the nodes.
    /// </summary>
    [Fact]
    public void A_placement_gap_names_the_shared_file()
    {
        // A competition the taxonomy places nowhere, present in every locale.
        var issue = new TaxonomyRegistryIssue(
            "csmo", NotPlaced: true, MissingLocales: [], CarriesNestedCompetitions: false);

        // The clause names the file that lists the nodes
        Assert.Equal(
            "no place in the taxonomy (not in metadata.shared.json, and no container in it leaves it to the database)",
            issue.Gaps);
    }

    /// <summary>
    /// A localization gap lists exactly the missing locales, lowercased.
    /// </summary>
    [Fact]
    public void A_locale_gap_lists_the_missing_locales()
    {
        // Placed, missing Czech and English names.
        var issue = new TaxonomyRegistryIssue(
            "csmo-a-iii", NotPlaced: false, MissingLocales: [Language.CS, Language.EN],
            CarriesNestedCompetitions: false);

        // Only the missing languages are listed
        Assert.Equal("no localized name in cs, en", issue.Gaps);
    }

    /// <summary>
    /// A registered competition that turns out to carry a generation below it says so, since whoever named it has
    /// to name one of the competitions below instead.
    /// </summary>
    [Fact]
    public void A_container_says_to_name_one_of_the_competitions_below_it()
    {
        // A category, fully registered, named as though it were a sitting.
        var issue = new TaxonomyRegistryIssue(
            "csmo-a", NotPlaced: false, MissingLocales: [],
            CarriesNestedCompetitions: true);

        // The clause says to name one of the competitions below
        Assert.Equal("competitions nested below it, so one of those is named instead", issue.Gaps);
    }

    /// <summary>
    /// A competition can be short in several ways at once, and then every gap appears rather than the first one
    /// found.
    /// </summary>
    [Fact]
    public void Several_gaps_at_once_are_all_reported()
    {
        // No place and no Slovak name.
        var issue = new TaxonomyRegistryIssue(
            "x", NotPlaced: true, MissingLocales: [Language.SK],
            CarriesNestedCompetitions: false);

        // Both phrasings present, placement first.
        Assert.Equal(
            "no place in the taxonomy (not in metadata.shared.json, and no container in it leaves it to the database); "
            + "no localized name in sk",
            issue.Gaps);
    }
}

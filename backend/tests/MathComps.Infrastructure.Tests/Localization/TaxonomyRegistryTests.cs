using MathComps.Infrastructure.Constants;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using MathComps.Shared.Serialization;

namespace MathComps.Infrastructure.Tests.Localization;

/// <summary>
/// Tests <see cref="TaxonomyRegistry"/> against the real on-disk resource files (metadata.shared.json and one
/// metadata file per language), which the test project copies to its output, and against hosted texts built in the
/// test.
/// </summary>
public class TaxonomyRegistryTests
{
    /// <summary>
    /// The registry holding what the files say and no hosted competition's texts.
    /// </summary>
    private readonly TaxonomyRegistry _registry = new([]);

    #region Shared structure

    /// <summary>
    /// The roots must come back in display order, since array position is what encodes that order.
    /// </summary>
    [Fact]
    public void Shared_roots_are_in_display_order() =>
        // CSMO first … the site's own competitions last, placed after the archive's on purpose.
        Assert.Equal(
            ["csmo", "tst", "memo", "imo", "caps", "emo", "egmo", "tstc", "cpsj", "duogeo", "mathcomps"],
            [.. TaxonomyRegistry.Shared.ChildSlugs(parentPath: null)]);

    /// <summary>
    /// CSMO's children are its categories, and each category's children are its own rounds.
    /// </summary>
    [Fact]
    public void Shared_csmo_carries_its_categories_which_carry_their_rounds()
    {
        // Categories in sort order: A, B, C first, then Z de-chronologically (Z9 before Z4).
        Assert.Equal(
            ["a", "b", "c", "z9", "z8", "z7", "z6", "z5", "z4"], [.. TaxonomyRegistry.Shared.ChildSlugs("csmo")]);

        // And a category's own rounds hang one level below it.
        Assert.Equal(["i", "s", "ii", "iii"], [.. TaxonomyRegistry.Shared.ChildSlugs("csmo-a")]);
    }

    /// <summary>
    /// Which rounds a CSMO category runs differs per category, and the structure says so for each one.
    /// </summary>
    /// <param name="categoryPath">The category node's path.</param>
    /// <param name="rounds">The rounds that category actually runs, in sort order.</param>
    [Theory]
    [InlineData("csmo-a", new[] { "i", "s", "ii", "iii" })]
    [InlineData("csmo-z9", new[] { "i", "ii", "iii" })]
    [InlineData("csmo-z4", new[] { "i", "ii" })]
    public void Shared_expresses_the_per_category_round_differences(string categoryPath, string[] rounds) =>
        // The category's rounds, in sort order
        Assert.Equal(rounds, TaxonomyRegistry.Shared.ChildSlugs(categoryPath));

    /// <summary>
    /// A competition with no categories carries its rounds as its own children.
    /// </summary>
    /// <param name="slug">The competition slug under test.</param>
    /// <param name="rounds">The rounds expected for that competition, in sort order.</param>
    [Theory]
    [InlineData("memo", new[] { "i", "t" })]
    [InlineData("cpsj", new[] { "i", "t" })]
    [InlineData("tst", new[] { "d1", "d2", "d3", "d4", "d5" })]
    [InlineData("duogeo", new[] { "zs", "ss" })]
    public void Shared_category_less_competitions_carry_their_rounds_directly(string slug, string[] rounds) =>
        // The rounds hang directly below the competition
        Assert.Equal(rounds, TaxonomyRegistry.Shared.ChildSlugs(slug));

    /// <summary>
    /// A competition that runs as one flat sitting is a leaf, with no children at all, which is what its problems
    /// hanging off the competition itself looks like.
    /// </summary>
    /// <param name="slug">The flat competition slug under test.</param>
    [Theory]
    [InlineData("imo")]
    [InlineData("caps")]
    [InlineData("egmo")]
    [InlineData("emo")]
    [InlineData("tstc")]
    public void Shared_flat_competitions_are_leaves(string slug) =>
        // A flat competition has no children
        Assert.Empty(TaxonomyRegistry.Shared.ChildSlugs(slug));

    #endregion

    #region Node-name resolution: exact strings (regression guard)

    /// <summary>
    /// Node names must resolve to the exact strings the locale files carry, at every depth of the tree and in
    /// every language.
    /// </summary>
    /// <param name="language">The locale to resolve in.</param>
    /// <param name="path">The node's path.</param>
    /// <param name="expectedShort">The expected short name.</param>
    /// <param name="expectedFull">The expected full name.</param>
    [Theory]
    // A root competition: how one that runs as a single flat sitting is addressed.
    [InlineData(Language.EN, "imo", "IMO", "International Mathematical Olympiad")]
    [InlineData(Language.EN, "egmo", "EGMO", "European Girl's Mathematical Olympiad")]
    [InlineData(Language.EN, "emo", "EMO", "European Mathematical Olympiad")]
    [InlineData(Language.SK, "caps", "CAPS", "Czech-Austrian-Polish-Slovak Match")]
    // A category, which is named per competition rather than globally.
    [InlineData(Language.SK, "csmo-a", "A", "Kategória A")]
    [InlineData(Language.CS, "csmo-z9", "Z9", "Kategorie Z9")]
    [InlineData(Language.EN, "csmo-z4", "Z4", "Category Z4")]
    // CSMO category A: the full four-round shape.
    [InlineData(Language.EN, "csmo-a-i", "Home Round", "Home Round")]
    [InlineData(Language.EN, "csmo-a-s", "School Round", "School Round")]
    [InlineData(Language.EN, "csmo-a-ii", "Regional Round", "Regional Round")]
    [InlineData(Language.EN, "csmo-a-iii", "National Round", "National Round")]
    // Category-dependent names: Z-categories rename round II to "District" and III to "Regional".
    [InlineData(Language.EN, "csmo-z5-ii", "District Round", "District Round")]
    [InlineData(Language.EN, "csmo-z5-iii", "Regional Round", "Regional Round")]
    // Z4 is the odd one out: round II is "School Round" and it has no round III.
    [InlineData(Language.EN, "csmo-z4-ii", "School Round", "School Round")]
    // Rounds hanging straight off a category-less competition.
    [InlineData(Language.EN, "memo-i", "Individual", "Individual Round")]
    [InlineData(Language.EN, "memo-t", "Team", "Team Round")]
    [InlineData(Language.EN, "tst-d1", "Day 1", "Day 1")]
    // DuoGeo's two school-level rounds.
    [InlineData(Language.EN, "duogeo-zs", "Elementary", "Elementary School")]
    [InlineData(Language.SK, "duogeo-ss", "SŠ", "Kategória SŠ")]
    // Slovak: category-dependent difference (Krajské vs Okresné kolo).
    [InlineData(Language.SK, "csmo-a-ii", "Krajské kolo", "Krajské kolo")]
    [InlineData(Language.SK, "csmo-z5-ii", "Okresné kolo", "Okresné kolo")]
    [InlineData(Language.SK, "csmo-z4-ii", "Školské kolo", "Školské kolo")]
    [InlineData(Language.SK, "csmo-a-iii", "Celoštátne kolo", "Celoštátne kolo")]
    [InlineData(Language.SK, "memo-i", "Individual", "Individuálna časť")]
    [InlineData(Language.SK, "tst-d1", "1. deň", "1. deň")]
    // Czech: same paths, Czech strings.
    [InlineData(Language.CS, "csmo-z5-ii", "Okresní kolo", "Okresní kolo")]
    [InlineData(Language.CS, "csmo-z4-ii", "Školní kolo", "Školní kolo")]
    [InlineData(Language.CS, "csmo-a-iii", "Celostátní kolo", "Celostátní kolo")]
    [InlineData(Language.CS, "memo-i", "Individual", "Individuální část")]
    [InlineData(Language.CS, "tst-d1", "1. den", "1. den")]
    public void Node_names_resolve_at_every_depth(
        Language language,
        string path,
        string expectedShort,
        string expectedFull)
    {
        // Short and full names are both keyed by the node's own path.
        Assert.Equal(expectedShort, _registry.GetNodeShortName(language, path));
        Assert.Equal(expectedFull, _registry.GetNodeFullName(language, path));
    }

    /// <summary>
    /// A path that doesn't exist in the locale files must throw.
    /// </summary>
    [Fact]
    public void Missing_node_throws()
    {
        // Z4 has no national round (no csmo-z4-iii key), so resolution must fail.
        Assert.Throws<InvalidOperationException>(
            () => _registry.GetNodeShortName(Language.EN, "csmo-z4-iii"));
    }

    #endregion

    #region Exhaustive parity sweep

    /// <summary>
    /// Every competition node the files name must resolve to a non-empty short and full label in every language.
    /// </summary>
    /// <param name="language">The locale to sweep.</param>
    [Theory]
    [InlineData(Language.SK)]
    [InlineData(Language.CS)]
    [InlineData(Language.EN)]
    public void Every_real_competition_node_resolves_to_a_non_empty_label(Language language)
    {
        // Walk every real node path …
        foreach (var path in RealCompetitionPaths())
        {
            // … and assert both names resolve to something non-blank.
            Assert.False(string.IsNullOrWhiteSpace(_registry.GetNodeShortName(language, path)));
            Assert.False(string.IsNullOrWhiteSpace(_registry.GetNodeFullName(language, path)));
        }
    }

    /// <summary>
    /// No locale may name a node the structure doesn't list, and none may name a hosted competition, which the
    /// database names. Together with the sweep above this pins the two halves of the taxonomy to each other: the
    /// files name exactly the structure's nodes outside the hosted root, so a node can never be added to one and
    /// forgotten in the other, and no node has two homes for its names.
    /// </summary>
    /// <param name="language">The locale to check.</param>
    [Theory]
    [InlineData(Language.SK)]
    [InlineData(Language.CS)]
    [InlineData(Language.EN)]
    public void Every_locale_name_belongs_to_a_registered_node(Language language)
    {
        // The paths the structure carries outside the hosted competitions
        var registered = RealCompetitionPaths().ToHashSet();

        // The paths this locale names.
        var named = LoadLocale(language).Nodes.Keys.ToList();

        // A name with no structure behind it is dead weight that no reader can ever reach.
        Assert.Empty(named.Where(path => !registered.Contains(path) && !IsHosted(path)));

        // A hosted competition named here would be named by the database as well.
        Assert.Empty(named.Where(IsHosted));
    }

    /// <summary>
    /// Whether a path is a competition the site hosts, which the database names rather than the files.
    /// </summary>
    /// <param name="path">The node's path.</param>
    /// <returns>True when the path is the hosted root or under it.</returns>
    private static bool IsHosted(string path) =>
        TaxonomySlugs.IsAtOrUnder(path, HostedTaxonomy.RootSlug);

    /// <summary>
    /// Every node path the files name, root-first, at every depth.
    /// </summary>
    /// <returns>Every valid node path the files name.</returns>
    private static IEnumerable<string> RealCompetitionPaths() =>
        // Start at the roots, which extend nothing, and leave the hosted competitions to the database.
        StructurePaths.Under(TaxonomyRegistry.Shared.Nodes, parentPath: null).Where(path => !IsHosted(path));

    /// <summary>
    /// Deserializes one locale's name map from the same resource file the registry loads, so the parity sweep
    /// can compare the two halves of the taxonomy directly.
    /// </summary>
    /// <param name="language">The locale to load.</param>
    /// <returns>That locale's metadata.</returns>
    private static PerLocaleMetadata LoadLocale(Language language) =>
        File.ReadAllText(Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                LocalizationConstants.MetadataDirectory,
                $"metadata.{language.ToString().ToLowerInvariant()}.json"))
            .FromJson<PerLocaleMetadata>();

    #endregion

    #region Registry-link validation

    /// <summary>
    /// A fully registered competition, with every competition on its path placed by the structure and named in
    /// every language and the one it names a sitting, produces no registry-link issues at any depth.
    /// </summary>
    /// <param name="competitionPath">The path the draft names its competition by.</param>
    [Theory]
    [InlineData("csmo-a-iii")]
    [InlineData("csmo-z5-ii")]
    [InlineData("memo-i")]
    [InlineData("tst-d1")]
    [InlineData("imo")]
    public void Registered_competition_has_no_issues(string competitionPath) =>
        // A registered competition leaves nothing to report
        Assert.Empty(_registry.ValidateTaxonomyRegistration(competitionPath));

    /// <summary>
    /// An unknown competition is reported as absent from the shared structure and from every locale.
    /// </summary>
    [Fact]
    public void Unknown_competition_is_reported_structurally_and_in_all_locales()
    {
        // Validate a path whose root doesn't exist anywhere.
        var issues = _registry.ValidateTaxonomyRegistration("nope-i");

        // The root's issue
        var rootIssue = issues.Single(issue => issue.Path == "nope");

        // It flags the placement gap and every missing language
        Assert.True(rootIssue.NotPlaced);
        Assert.Equal([Language.SK, Language.CS, Language.EN], rootIssue.MissingLocales.AsEnumerable());
    }

    /// <summary>
    /// Every competition on the path is checked, so a path unregistered from its root down reports one issue per
    /// segment rather than stopping at the first.
    /// </summary>
    [Fact]
    public void Every_competition_on_an_unregistered_path_is_reported()
    {
        // Nothing on this path is registered, at any of its four levels.
        var issues = _registry.ValidateTaxonomyRegistration("nope-mid-low-round");

        // One issue per segment, keyed by that segment's own path.
        Assert.Equal(
            ["nope", "nope-mid", "nope-mid-low", "nope-mid-low-round"],
            issues.Select(issue => issue.Path));
    }

    /// <summary>
    /// A path segment a real competition doesn't carry is reported at that segment, leaving the ones above it
    /// alone.
    /// </summary>
    [Fact]
    public void Unknown_segment_under_a_real_competition_is_reported()
    {
        // CSMO category A has no round "zzz".
        var issues = _registry.ValidateTaxonomyRegistration("csmo-a-zzz");

        // Only the unregistered segment is flagged; what sits above it is fine.
        var issue = Assert.Single(issues);
        Assert.Equal("csmo-a-zzz", issue.Path);
        Assert.True(issue.NotPlaced);
    }

    /// <summary>
    /// Naming a competition that carries a generation below it is caught: those are the competitions the draft was
    /// supposed to pick from, so the problems have no sitting to hang off.
    /// </summary>
    [Fact]
    public void Competition_that_carries_nested_competitions_is_reported()
    {
        // CSMO category A carries its rounds, so it is a container rather than a sitting.
        var issues = _registry.ValidateTaxonomyRegistration("csmo-a");

        // It is registered and localized, so the nesting is the only gap.
        var issue = Assert.Single(issues);
        Assert.Equal("csmo-a", issue.Path);
        Assert.True(issue.CarriesNestedCompetitions);
        Assert.False(issue.NotPlaced);
        Assert.Empty(issue.MissingLocales);
    }

    #endregion

    #region Hosted competitions

    /// <summary>
    /// A hosted competition the database names under a container the structure file leaves to it has a place, and
    /// nothing is amiss when it is named in every language.
    /// </summary>
    [Fact]
    public void A_hosted_competition_under_an_open_container_is_placed()
    {
        // A node the files do not list, named in every language, under the ones above it
        var registry = new TaxonomyRegistry(
            [.. SpecialContainer(), .. HostedNames.Texts("mathcomps-special-county_a")]);

        // Validating the node
        var issues = registry.ValidateTaxonomyRegistration("mathcomps-special-county_a");

        // Nothing to report, so a draft or a group can name it
        Assert.Empty(issues);
    }

    /// <summary>
    /// A competition under a container the structure file leaves to the database has no place until the database
    /// holds texts for it.
    /// </summary>
    [Fact]
    public void A_competition_under_an_open_container_nothing_names_is_not_placed() =>
        // The container is named, the competition under it is not
        Assert.False(new TaxonomyRegistry(SpecialContainer()).IsPlaced("mathcomps-special-county_a"));

    /// <summary>
    /// A hosted competition the database names is placed only where the structure file leaves room for one: a
    /// container listing its own sittings has them all, and a leaf has no room for any.
    /// </summary>
    /// <param name="competitionPath">The path the texts are written for.</param>
    [Theory]
    [InlineData("mathcomps-nonesuch")]
    [InlineData("mathcomps-practice-extra")]
    [InlineData("mathcomps-special-county_a-extra")]
    [InlineData("csmo-a-zzz")]
    public void A_hosted_competition_the_structure_leaves_no_room_for_is_not_placed(string competitionPath)
    {
        // Named in every language, which is not what places it
        var registry = new TaxonomyRegistry(HostedNames.Texts(competitionPath));

        // Validating the competition
        var issues = registry.ValidateTaxonomyRegistration(competitionPath);

        // The competition itself is the one that has no place
        var issue = Assert.Single(issues, found => found.Path == competitionPath);
        Assert.True(issue.NotPlaced);
    }

    /// <summary>
    /// A container the structure file leaves to the database is still a container: naming it is refused like naming
    /// any other competition with sittings below it.
    /// </summary>
    [Fact]
    public void An_open_container_is_not_a_sitting()
    {
        // The special competitions' container, named in every language
        var registry = new TaxonomyRegistry(HostedNames.Texts("mathcomps-special"));

        // Validating the container as though it were a sitting
        var issues = registry.ValidateTaxonomyRegistration("mathcomps-special");

        // Registered, so the nesting is the only gap
        var issue = Assert.Single(issues, found => found.Path == "mathcomps-special");
        Assert.True(issue.CarriesNestedCompetitions);
        Assert.False(issue.NotPlaced);
    }

    /// <summary>
    /// A hosted competition named in some languages only is reported with the ones it lacks.
    /// </summary>
    [Fact]
    public void A_hosted_competition_missing_a_language_says_which()
    {
        // Named in Slovak only, under the ones above it
        var registry = new TaxonomyRegistry(
            [
                .. SpecialContainer(),
                .. HostedNames.Texts("mathcomps-special-county_a").Where(text => text.Language == Language.SK),
            ]);

        // Validating the node
        var issues = registry.ValidateTaxonomyRegistration("mathcomps-special-county_a");

        // Placed, so the languages are the only gap
        var issue = Assert.Single(issues);
        Assert.Equal([Language.CS, Language.EN], issue.MissingLocales.AsEnumerable());
        Assert.False(issue.NotPlaced);
    }

    /// <summary>
    /// A node both the files and the database name has two homes for its names, which the registry refuses to
    /// choose between.
    /// </summary>
    [Fact]
    public void A_node_the_files_and_the_database_both_name_is_refused() =>
        // Two homes for one node's names are refused
        Assert.Throws<InvalidOperationException>(() => new TaxonomyRegistry(HostedNames.Texts("csmo-a")));

    /// <summary>
    /// Replacing a node's texts leaves every other node's as they were.
    /// </summary>
    [Fact]
    public void Replacing_one_nodes_texts_leaves_the_others()
    {
        // Two nodes named
        var registry = new TaxonomyRegistry(
            [.. HostedNames.Texts("mathcomps-special-county_a"), .. HostedNames.Texts("mathcomps-special-school_bc")]);

        // The first named again, differently
        var renamed = registry.With(
            [.. HostedNames.Texts("mathcomps-special-county_a").Select(text =>
            {
                // The new short name
                text.ShortName = "Renamed";

                // The text carrying it
                return text;
            })]);

        // The first has the new name, the second the one it had
        Assert.Equal("Renamed", renamed.GetNodeShortName(Language.EN, "mathcomps-special-county_a"));
        Assert.Equal(
            registry.GetNodeShortName(Language.EN, "mathcomps-special-school_bc"),
            renamed.GetNodeShortName(Language.EN, "mathcomps-special-school_bc"));
    }

    #endregion

    #region URL names

    /// <summary>
    /// Every URL name a node is given leads back to the node that claimed it, whichever language wrote it. This is
    /// what makes a link pasted between readers of different languages resolve.
    /// </summary>
    [Fact]
    public void Every_url_name_leads_back_to_its_own_node()
    {
        // Two hosted competitions, named in every language
        var paths = new[] { "mathcomps-special-county_a", "mathcomps-special-school_bc" };
        var registry = new TaxonomyRegistry([.. paths.SelectMany(HostedNames.Texts)]);

        // Every name any language gives either one resolves to the one that wrote it
        Assert.All(paths, path =>
            Assert.All(registry.GetNodeUrlSlugs(path).Values, urlSlug =>
                Assert.Equal(path, registry.FindNodePathByUrlSlug(urlSlug))));
    }

    /// <summary>
    /// A node may give the same URL name in two languages, since the name still leads to that one node.
    /// </summary>
    [Fact]
    public void A_node_may_repeat_a_url_name_across_languages()
    {
        // Slovak and Czech writing the same name
        var texts = HostedNames.Texts("mathcomps-special-county_a").ToList();
        var slovak = texts.Single(text => text.Language == Language.SK);
        texts.Single(text => text.Language == Language.CS).UrlSlug = slovak.UrlSlug;

        // The registry built over them
        var registry = new TaxonomyRegistry(texts);

        // The name still leads to the node
        Assert.Equal("mathcomps-special-county_a", registry.FindNodePathByUrlSlug(slovak.UrlSlug!));
    }

    /// <summary>
    /// A name two different nodes both claim would send one competition's URL to the other, so the registry is
    /// never built over one.
    /// </summary>
    [Fact]
    public void A_url_name_two_nodes_claim_is_refused()
    {
        // Two nodes, the second taking the first's Czech name
        var first = HostedNames.Texts("mathcomps-special-county_a").ToList();
        var second = HostedNames.Texts("mathcomps-special-school_bc").ToList();
        var taken = first.Single(text => text.Language == Language.CS).UrlSlug;
        second.Single(text => text.Language == Language.CS).UrlSlug = taken;

        // Refused
        Assert.Throws<InvalidOperationException>(() => new TaxonomyRegistry([.. first, .. second]));
    }

    /// <summary>
    /// A name no language gives to anything resolves to nothing, which is how an unknown URL is turned away.
    /// </summary>
    [Fact]
    public void A_name_nothing_carries_resolves_to_nothing() =>
        // No node carries the name
        Assert.Null(_registry.FindNodePathByUrlSlug("nothing-is-called-this"));

    #endregion

    #region Descriptions

    /// <summary>
    /// A node described in one language but not another is a fault in the data, so reading its descriptions throws.
    /// </summary>
    [Fact]
    public void A_description_written_in_only_some_languages_is_refused()
    {
        // Described in Slovak only
        var texts = HostedNames.Texts("mathcomps-special-county_a").ToList();
        texts.Single(text => text.Language == Language.SK).Description = "A sentence.";
        var registry = new TaxonomyRegistry(texts);

        // Reading it throws
        Assert.Throws<InvalidOperationException>(() => registry.GetNodeDescriptions("mathcomps-special-county_a"));
    }

    /// <summary>
    /// A node no language describes says nothing beyond its name.
    /// </summary>
    [Fact]
    public void A_node_no_language_describes_has_no_description()
    {
        // Named, and described nowhere
        var registry = new TaxonomyRegistry(HostedNames.Texts("mathcomps-special-county_a"));

        // Nothing to say about it
        Assert.Null(registry.GetNodeDescriptions("mathcomps-special-county_a"));
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Builds the texts of the nodes a special competition hangs beneath, since validating it checks every node on
    /// its path for a name.
    /// </summary>
    /// <returns>One text per language for the hosted root and for the special container.</returns>
    private static IEnumerable<CompetitionText> SpecialContainer() =>
        HostedNames.Texts(HostedTaxonomy.RootSlug).Concat(HostedNames.Texts(HostedTaxonomy.SpecialPath));

    #endregion
}

using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Localization;

/// <summary>
/// Tests <see cref="MetadataLocalizationService"/> against a database the migrations built: the hosted competitions
/// are named by the database, and what is stored after one read is in the next.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class MetadataLocalizationServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IMetadataLocalizationService>(fixture)
{
    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services) =>
        // The service under test
        services.AddLocalization();

    /// <inheritdoc/>
    protected override Task SeedDataAsync(MathCompsDbContext context) =>
        // The migrations' own rows are what these tests read
        Task.CompletedTask;

    /// <summary>
    /// Every hosted node the structure file lists is named in every language, short and full.
    /// </summary>
    [Fact]
    public Task Every_hosted_node_the_structure_lists_is_named_in_every_language() => RunTestAsync(async service =>
    {
        // The taxonomy as the migrations leave it
        var registry = await service.ReadRegistryAsync();

        // Every node the structure lists at or under the hosted root, however deep
        var paths = StructurePaths.Under(
            TaxonomyRegistry.Shared.Nodes.Where(node => node.Slug == HostedTaxonomy.RootSlug), parentPath: null)
            .ToList();

        // The root and what hangs off it, so the sweep below has something to check
        Assert.Contains(HostedTaxonomy.ProposalsPath, paths);

        // Each named in every language, by a name and a full name that say something
        Assert.All(paths, path => Assert.All(Enum.GetValues<Language>(), language =>
        {
            Assert.False(string.IsNullOrWhiteSpace(registry.GetNodeShortName(language, path)));
            Assert.False(string.IsNullOrWhiteSpace(registry.GetNodeFullName(language, path)));
        }));
    });

    /// <summary>
    /// Every node a problem of the site's own is addressed under carries a URL name in every language, each leading
    /// back to the node. Reading the names throws on the first language missing one.
    /// </summary>
    /// <param name="path">The node's path.</param>
    [Theory]
    [InlineData("mathcomps-practice")]
    [InlineData("mathcomps-elementary-september")]
    [InlineData("mathcomps-intermediate-september")]
    [InlineData("mathcomps-advanced-september")]
    [InlineData("mathcomps-proposals")]
    public Task A_node_a_problem_is_addressed_under_is_named_in_every_language(string path) =>
        RunTestAsync(async service =>
        {
            // The taxonomy as the migrations leave it
            var registry = await service.ReadRegistryAsync();

            // The URL names, one per language
            var urlSlugs = registry.GetNodeUrlSlugs(path);

            // Every language has one
            Assert.Equal(Enum.GetValues<Language>().Order(), urlSlugs.Keys.Order());

            // Each leads back to the node
            Assert.All(urlSlugs.Values, urlSlug => Assert.Equal(path, registry.FindNodePathByUrlSlug(urlSlug)));
        });

    /// <summary>
    /// A competition declared after a read is in the next one, whichever process declared it. This is what lets a
    /// group go on the site without the service that reads it being restarted.
    /// </summary>
    [Fact]
    public Task A_competition_stored_after_one_read_is_in_the_next() => RunTestAsync(async service =>
    {
        // A read before anything is stored for the node
        var before = await service.ReadRegistryAsync();

        // The node's texts, one per language
        var texts = HostedNames.Texts("mathcomps-special-county_a").ToList();

        // Stored the way a declaration stores them
        await QueryAsync(context =>
        {
            // Add the node's texts
            context.CompetitionTexts.AddRange(texts);

            // Save the texts
            return context.SaveChangesAsync();
        });

        // The earlier read is a snapshot, so it still knows nothing of the node
        Assert.Throws<InvalidOperationException>(
            () => before.GetNodeShortName(Language.EN, "mathcomps-special-county_a"));

        // A read since the texts were stored
        var after = await service.ReadRegistryAsync();

        // It sees the node, named in its own language
        Assert.Equal(
            texts.Single(text => text.Language == Language.EN).ShortName,
            after.GetNodeShortName(Language.EN, "mathcomps-special-county_a"));
    });
}

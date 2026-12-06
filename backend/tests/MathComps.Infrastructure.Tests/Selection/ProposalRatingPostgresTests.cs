using MathComps.Domain.Contracts.Selection;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Selection;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MathComps.Infrastructure.Tests.Selection;

/// <summary>
/// Covers the ratings <see cref="ProposalService"/> writes and <see cref="ProblemSelectionService"/> reads. A rating
/// holds a beauty and a difficulty on each scale the proposal's organization rates: one scale naming no category, or
/// one per category. The service and the database each hold every score to its organization's top for it.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class ProposalRatingPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IProposalService>(fixture)
{
    /// <summary>
    /// The olympiad's slug. It rates beauty up to 7, and a difficulty for Junior and for Senior, each up to 6.
    /// </summary>
    private const string Olympiad = "olympiad";

    /// <summary>
    /// A proposal in MathComps' pool, which rates beauty and one difficulty up to 5.
    /// </summary>
    private Guid _mathCompsProposalId;

    /// <summary>
    /// A proposal in the olympiad's pool.
    /// </summary>
    private Guid _olympiadProposalId;

    /// <summary>
    /// A reviewer rating the proposals.
    /// </summary>
    private readonly Guid _raterId = Guid.CreateVersion7();

    /// <summary>
    /// Another reviewer rating the proposals.
    /// </summary>
    private readonly Guid _otherRaterId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services) =>
        // The services under test, with the rest of the selection.
        services.AddProblemSelectionServices();

    /// <summary>
    /// A rating replaces what the reviewer gave before, every score at once, and leaves every other reviewer's
    /// rating standing. A write that matched the proposal alone would overwrite the other reviewer's.
    /// </summary>
    [Fact]
    public Task A_rating_replaces_the_raters_own_and_leaves_the_rest() => RunTestAsync(async service =>
    {
        // The other reviewer's rating
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _otherRaterId,
            beauty: 2, difficulties: [new(null, 3)], difficulty: null);

        // The rater's first rating
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 4, difficulties: [new(null, 1)], difficulty: null);

        // Replaced, the difficulty now left out
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId, beauty: 5, difficulties: [], difficulty: null);

        // The beauties: the rater's as replaced, the other reviewer's as given
        Assert.Equal([(_otherRaterId, 2), (_raterId, 5)], await RatingsAsync(_mathCompsProposalId));

        // The difficulties: the other reviewer's as given, the rater's taken back
        Assert.Equal([(_otherRaterId, null, 3)], await DifficultiesAsync(_mathCompsProposalId));
    });

    /// <summary>
    /// Giving no score at all takes the rating back, its difficulties with it, since a rating holding none says
    /// nothing.
    /// </summary>
    [Fact]
    public Task Giving_no_score_takes_the_rating_back() => RunTestAsync(async service =>
    {
        // Rated on both of the olympiad's scales
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 3, difficulties: [new("Junior", 4), new("Senior", 5)], difficulty: null);

        // Taken back
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId, beauty: null, difficulties: [], difficulty: null);

        // No rating left
        Assert.Empty(await RatingsAsync(_olympiadProposalId));

        // And no difficulty
        Assert.Empty(await DifficultiesAsync(_olympiadProposalId));
    });

    /// <summary>
    /// A score below one, past its scale's top or between two tenths is refused and writes nothing, whichever aspect
    /// it scores. Each top is its organization's, so the olympiad takes the 7 and the 6 that MathComps refuses.
    /// </summary>
    [Fact]
    public Task A_score_off_its_scale_or_between_its_steps_is_refused() => RunTestAsync(async service =>
    {
        // A beauty below the scale
        await Assert.ThrowsAsync<ProposalRatingValueException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 0, difficulties: [new(null, 3)], difficulty: null));

        // A beauty between two tenths
        await Assert.ThrowsAsync<ProposalRatingValueException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 2.35m, difficulties: [], difficulty: null));

        // A beauty a tenth past MathComps' top
        await Assert.ThrowsAsync<ProposalRatingValueException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 5.1m, difficulties: [], difficulty: null));

        // A beauty a tenth past the olympiad's top
        await Assert.ThrowsAsync<ProposalRatingValueException>(
            () => service.RateAsync(
                Olympiad, _olympiadProposalId, _raterId, beauty: 7.1m, difficulties: [], difficulty: null));

        // A difficulty a tenth past MathComps' top
        await Assert.ThrowsAsync<ProposalRatingValueException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 3, difficulties: [new(null, 5.1m)], difficulty: null));

        // A Senior difficulty a tenth past the olympiad's top
        await Assert.ThrowsAsync<ProposalRatingValueException>(() => service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId, beauty: 3, difficulties: [new("Senior", 6.1m)], difficulty: null));

        // Nothing written on MathComps' proposal
        Assert.Empty(await RatingsAsync(_mathCompsProposalId));

        // Nor on the olympiad's
        Assert.Empty(await RatingsAsync(_olympiadProposalId));

        // The ends of MathComps' scales
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 1, difficulties: [new(null, 5)], difficulty: null);

        // The olympiad's tops
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId, beauty: 7, difficulties: [new("Senior", 6)], difficulty: null);

        // MathComps' difficulty at its top
        Assert.Equal([(_raterId, null, 5)], await DifficultiesAsync(_mathCompsProposalId));

        // The olympiad's beauty at its top
        Assert.Equal([(_raterId, 7)], await RatingsAsync(_olympiadProposalId));

        // And its Senior difficulty at its top
        Assert.Equal([(_raterId, "Senior", 6)], await DifficultiesAsync(_olympiadProposalId));

        // Tenths
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 3.7m, difficulties: [new(null, 4.2m)], difficulty: null);

        // The beauty on a tenth
        Assert.Equal([(_raterId, 3.7m)], await RatingsAsync(_mathCompsProposalId));

        // And the difficulty
        Assert.Equal([(_raterId, null, 4.2m)], await DifficultiesAsync(_mathCompsProposalId));
    });

    /// <summary>
    /// A rating replaces the reviewer's difficulties scale by scale: a scale scored again takes the new score, a
    /// scale left out loses its score, and a scale scored for the first time gains one.
    /// </summary>
    [Fact]
    public Task A_rating_replaces_its_difficulties_scale_by_scale() => RunTestAsync(async service =>
    {
        // Junior and Senior scored
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 4, difficulties: [new("Junior", 2), new("Senior", 3)], difficulty: null);

        // Senior scored again, Junior left out
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId, beauty: 4, difficulties: [new("Senior", 3.5m)], difficulty: null);

        // Senior alone, with its new score
        Assert.Equal([(_raterId, "Senior", 3.5m)], await DifficultiesAsync(_olympiadProposalId));

        // Junior scored again beside Senior, the beauty left out
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: null, difficulties: [new("Junior", 1), new("Senior", 3.5m)], difficulty: null);

        // No beauty
        Assert.Equal([(_raterId, null)], await RatingsAsync(_olympiadProposalId));

        // Both difficulties, in the order the categories run
        Assert.Equal(
            [(_raterId, "Junior", 1), (_raterId, "Senior", 3.5m)],
            await DifficultiesAsync(_olympiadProposalId));
    });

    /// <summary>
    /// A difficulty is refused, writing nothing, on a scale the proposal's organization does not rate: the scale
    /// naming no category where it rates per category, a category where it rates one difficulty, and a category of
    /// another organization. A page read before an organization switched would send the first two.
    /// </summary>
    [Fact]
    public Task A_difficulty_on_a_scale_the_organization_does_not_rate_is_refused() => RunTestAsync(async service =>
    {
        // The olympiad's proposal given a difficulty naming no category
        await Assert.ThrowsAsync<ProposalRatingScaleException>(
            () => service.RateAsync(
                Olympiad, _olympiadProposalId, _raterId, beauty: 3, difficulties: [new(null, 2)], difficulty: null));

        // MathComps' proposal given one of MathComps' own categories
        await Assert.ThrowsAsync<ProposalRatingScaleException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 3, difficulties: [new("advanced", 2)], difficulty: null));

        // The olympiad's proposal given MathComps' category
        await Assert.ThrowsAsync<ProposalRatingScaleException>(
            () => service.RateAsync(
                Olympiad, _olympiadProposalId, _raterId,
                beauty: 3, difficulties: [new("advanced", 2)], difficulty: null));

        // Nothing written on MathComps' proposal
        Assert.Empty(await RatingsAsync(_mathCompsProposalId));

        // Nor on the olympiad's
        Assert.Empty(await RatingsAsync(_olympiadProposalId));
    });

    /// <summary>
    /// A rating scoring one scale twice is refused and writes nothing, since it leaves its score there unclear.
    /// </summary>
    [Fact]
    public Task One_scale_scored_twice_is_refused() => RunTestAsync(async service =>
    {
        // Senior scored twice
        await Assert.ThrowsAsync<ProposalRatingRepeatedScaleException>(() => service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 3, difficulties: [new("Senior", 2), new("Senior", 3)], difficulty: null));

        // Nothing written
        Assert.Empty(await RatingsAsync(_olympiadProposalId));
    });

    /// <summary>
    /// A difficulty given on its own is one more score on the scale naming no category. It lands there where the
    /// organization rates one difficulty. Beside another score on that scale, or where the organization rates per
    /// category, it is refused.
    /// </summary>
    [Fact]
    public Task A_difficulty_given_on_its_own_scores_the_scale_naming_no_category() => RunTestAsync(async service =>
    {
        // Beside a score already on the scale naming no category
        await Assert.ThrowsAsync<ProposalRatingRepeatedScaleException>(() => service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId,
            beauty: 4, difficulties: [new(null, 2)], difficulty: 3));

        // Where the organization rates per category
        await Assert.ThrowsAsync<ProposalRatingScaleException>(
            () => service.RateAsync(
                Olympiad, _olympiadProposalId, _raterId, beauty: 4, difficulties: [new("Senior", 2)], difficulty: 3));

        // On its own, listing no scales, where the organization rates one difficulty
        await service.RateAsync(
            Organization.MathCompsSlug, _mathCompsProposalId, _raterId, beauty: 4, difficulties: null, difficulty: 3);

        // Landed on the scale naming no category
        Assert.Equal([(_raterId, null, 3)], await DifficultiesAsync(_mathCompsProposalId));

        // And nothing on the olympiad's proposal
        Assert.Empty(await RatingsAsync(_olympiadProposalId));
    });

    /// <summary>
    /// A rating listing no difficulty scales is refused where the organization rates one per category, and the scores
    /// given there stay. A page read before the organization switched sends one.
    /// </summary>
    [Fact]
    public Task A_rating_listing_no_scales_is_refused_per_category() => RunTestAsync(async service =>
    {
        // Junior and Senior scored
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 4, difficulties: [new("Junior", 2), new("Senior", 3)], difficulty: null);

        // A new beauty, listing no scales
        await Assert.ThrowsAsync<ProposalRatingScaleException>(
            () => service.RateAsync(
                Olympiad, _olympiadProposalId, _raterId, beauty: 5, difficulties: null, difficulty: null));

        // The beauty as it was
        Assert.Equal([(_raterId, 4)], await RatingsAsync(_olympiadProposalId));

        // And the difficulties
        Assert.Equal(
            [(_raterId, "Junior", 2), (_raterId, "Senior", 3)],
            await DifficultiesAsync(_olympiadProposalId));
    });

    /// <summary>
    /// The database refuses a difficulty on another organization's category, whatever the writing code checks: the
    /// row's category key carries the row's organization, and the row's organization has to be its proposal's.
    /// </summary>
    [Fact]
    public Task The_database_refuses_a_difficulty_on_another_organizations_category() => RunTestAsync(async service =>
    {
        // The rater's rating of the olympiad's proposal, its beauty alone
        await service.RateAsync(Olympiad, _olympiadProposalId, _raterId, beauty: 3, difficulties: [], difficulty: null);

        // A difficulty on MathComps' advanced category written into it by hand
        var refusedCategory = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(async context =>
        {
            // The olympiad's id
            var olympiadId = await context.Organizations
                .Where(organization => organization.Slug == Olympiad)
                .Select(organization => organization.Id)
                .SingleAsync();

            // MathComps' advanced category
            var advancedId = await context.OrganizationCategories
                .Where(category => category.Organization.Slug == Organization.MathCompsSlug
                    && category.Name == "advanced")
                .Select(category => category.Id)
                .SingleAsync();

            // The row, otherwise one the olympiad takes
            context.ProposalRatingDifficulties.Add(new ProposalRatingDifficulty
            {
                ProposalId = _olympiadProposalId,
                UserId = _raterId,
                OrganizationId = olympiadId,
                CategoryId = advancedId,
                DifficultyTop = 6,
                Score = 2,
            });

            // Commit it
            await context.SaveChangesAsync();
        }));

        // Refused by the key matching the category together with the organization
        Assert.Equal(
            "fk_proposal_rating_difficulties_organization_categories_organi",
            Assert.IsType<PostgresException>(refusedCategory.InnerException).ConstraintName);

        // A difficulty naming no category written into it by hand, claiming MathComps for its organization
        var refusedOrganization = await Assert.ThrowsAsync<DbUpdateException>(() => QueryAsync(async context =>
        {
            // MathComps' id
            var mathCompsId = await context.Organizations
                .Where(organization => organization.Slug == Organization.MathCompsSlug)
                .Select(organization => organization.Id)
                .SingleAsync();

            // The row, otherwise one MathComps takes
            context.ProposalRatingDifficulties.Add(new ProposalRatingDifficulty
            {
                ProposalId = _olympiadProposalId,
                UserId = _raterId,
                OrganizationId = mathCompsId,
                DifficultyTop = 5,
                Score = 2,
            });

            // Commit it
            await context.SaveChangesAsync();
        }));

        // Refused by the key matching the proposal together with its organization
        Assert.Equal(
            "fk_proposal_rating_difficulties_proposals_proposal_id_organiza",
            Assert.IsType<PostgresException>(refusedOrganization.InnerException).ConstraintName);
    });

    /// <summary>
    /// A changed top carries over to the organization's ratings. A raised top reaches every row, and a top lowered
    /// below a score given is refused by that score's row. The rows' copies of the tops are kept in step by clauses
    /// the migration adds by hand, which a rebuilt foreign key would drop.
    /// </summary>
    [Fact]
    public Task A_changed_top_carries_over_to_the_ratings() => RunTestAsync(async service =>
    {
        // A beauty of 6.5 and a Senior difficulty of 5.5
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 6.5m, difficulties: [new("Senior", 5.5m)], difficulty: null);

        // The olympiad's tops raised to 8 and 7
        await QueryAsync(context => context.Database.ExecuteSqlAsync(
            $"UPDATE organizations SET beauty_top = 8, difficulty_top = 7 WHERE slug = {Olympiad}"));

        // The rows' copies raised with them
        Assert.Equal((8, 7), await QueryValueAsync(async context => (
            await context.ProposalRatings
                .Where(rating => rating.ProposalId == _olympiadProposalId)
                .Select(rating => rating.BeautyTop)
                .SingleAsync(),
            await context.ProposalRatingDifficulties
                .Where(difficulty => difficulty.ProposalId == _olympiadProposalId)
                .Select(difficulty => difficulty.DifficultyTop)
                .SingleAsync())));

        // The beauty top lowered to 6, below the beauty
        var beautyRefused = await Assert.ThrowsAsync<PostgresException>(() => QueryAsync(context =>
            context.Database.ExecuteSqlAsync($"UPDATE organizations SET beauty_top = 6 WHERE slug = {Olympiad}")));

        // Refused by the rating's row
        Assert.Equal("ck_proposal_rating_beauty_in_range", beautyRefused.ConstraintName);

        // The difficulty top lowered to 5, below the score
        var difficultyRefused = await Assert.ThrowsAsync<PostgresException>(() => QueryAsync(context =>
            context.Database.ExecuteSqlAsync($"UPDATE organizations SET difficulty_top = 5 WHERE slug = {Olympiad}")));

        // Refused by the score's row
        Assert.Equal("ck_proposal_rating_difficulty_score_in_range", difficultyRefused.ConstraintName);
    });

    /// <summary>
    /// An organization holding difficulties can't switch between one difficulty and one per category, since a score
    /// names a category exactly when its organization rates per category. A switch moves the scores off first.
    /// </summary>
    [Fact]
    public Task An_organization_holding_difficulties_cannot_switch() => RunTestAsync(async service =>
    {
        // A Senior difficulty
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId, beauty: 4, difficulties: [new("Senior", 3)], difficulty: null);

        // The olympiad switched to one difficulty
        var refused = await Assert.ThrowsAsync<PostgresException>(() => QueryAsync(context =>
            context.Database.ExecuteSqlAsync(
                $"UPDATE organizations SET rates_difficulty_per_category = false WHERE slug = {Olympiad}")));

        // Refused by the key matching the score's row to the organization's setting
        Assert.Equal("fk_proposal_rating_difficulties_organizations_organization_id_1", refused.ConstraintName);
    });

    /// <summary>
    /// The selection says how its organization rates: beauty's top, whether difficulty goes per category, and the
    /// difficulty's top. MathComps rates one difficulty, the olympiad one per category, each up to its own tops.
    /// </summary>
    [Fact]
    public async Task The_selection_says_how_its_organization_rates()
    {
        // MathComps' selection
        var mathComps = await SelectionAsync(Organization.MathCompsSlug);

        // Beauty and one difficulty, up to 5
        Assert.Equal((5, false, 5), (mathComps.BeautyTop, mathComps.RatesDifficultyPerCategory, mathComps.DifficultyTop));

        // The olympiad's selection
        var olympiad = await SelectionAsync(Olympiad);

        // Beauty up to 7, and a difficulty per category up to 6
        Assert.Equal((7, true, 6), (olympiad.BeautyTop, olympiad.RatesDifficultyPerCategory, olympiad.DifficultyTop));
    }

    /// <summary>
    /// A rating reads with its difficulties in the order its organization's categories run, however they were given.
    /// Where its organization rates per category, it reads no difficulty on the scale naming no category.
    /// </summary>
    [Fact]
    public Task A_rating_reads_with_its_difficulties_in_the_categories_order() => RunTestAsync(async service =>
    {
        // Senior given before Junior
        await service.RateAsync(
            Olympiad, _olympiadProposalId, _raterId,
            beauty: 4, difficulties: [new("Senior", 3), new("Junior", 2)], difficulty: null);

        // The rating, as the selection reads it
        var rating = (await SelectionAsync(Olympiad)).Proposals.Single().Ratings.Single();

        // Junior, then Senior
        Assert.Equal([new DifficultyScoreDto("Junior", 2), new DifficultyScoreDto("Senior", 3)], rating.Difficulties);

        // And nothing on the scale naming no category
        Assert.Null(rating.Difficulty);
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The season every round sits in
        var season = SelectionSeed.NewSeason(context);

        // The proposals round the pools are parked in
        var pool = SelectionSeed.NewProposalsRound(context, season);

        // MathComps' proposal
        _mathCompsProposalId = SelectionSeed.NewProposal(context, pool, 1, 1);

        // The olympiad, listing Junior and Senior
        var olympiadId = SelectionSeed.NewOrganization(context, Olympiad, "Junior", "Senior");

        // The olympiad's proposal
        _olympiadProposalId = SelectionSeed.NewProposal(context, olympiadId, pool, 1, 2);

        // The reviewers
        context.Users.AddRange(HostedSeed.NewUser(_raterId, "Rater"), HostedSeed.NewUser(_otherRaterId, "Other"));

        // Written
        await context.SaveChangesAsync();

        // The olympiad switched to beauty up to 7 and a difficulty per category up to 6, the way a hand-run script
        // switches one
        await context.Database.ExecuteSqlAsync($"""
            UPDATE organizations
            SET beauty_top = 7, rates_difficulty_per_category = true, difficulty_top = 6
            WHERE id = {olympiadId}
            """);
    }

    /// <summary>
    /// Reads the beauty of every rating of a proposal, by the raters' usernames.
    /// </summary>
    /// <param name="proposalId">The proposal.</param>
    /// <returns>Each rating's reviewer and beauty.</returns>
    private async Task<List<(Guid, decimal?)>> RatingsAsync(Guid proposalId)
    {
        // The proposal's ratings
        var ratings = await QueryValueAsync(context => context.ProposalRatings
            .Where(rating => rating.ProposalId == proposalId)
            .OrderBy(rating => rating.User.Username)
            .Select(rating => new { rating.UserId, rating.Beauty })
            .ToListAsync());

        // Each as its reviewer and beauty
        return [.. ratings.Select(rating => (rating.UserId, rating.Beauty))];
    }

    /// <summary>
    /// Reads every difficulty a proposal's ratings give it, by the raters' usernames, then in the order the categories
    /// run.
    /// </summary>
    /// <param name="proposalId">The proposal.</param>
    /// <returns>Each difficulty's reviewer, category name (null for the scale naming none) and score.</returns>
    private async Task<List<(Guid, string?, decimal)>> DifficultiesAsync(Guid proposalId)
    {
        // The proposal's difficulties
        var difficulties = await QueryValueAsync(context => context.ProposalRatingDifficulties
            .Where(difficulty => difficulty.ProposalId == proposalId)
            .Join(context.Users, difficulty => difficulty.UserId, user => user.Id, (difficulty, user) => new
            {
                difficulty.UserId,
                user.Username,
                Category = difficulty.Category == null ? null : difficulty.Category.Name,
                Position = difficulty.Category == null ? (int?)null : difficulty.Category.Position,
                difficulty.Score,
            })
            .OrderBy(difficulty => difficulty.Username)
            .ThenBy(difficulty => difficulty.Position)
            .ToListAsync());

        // Each as its reviewer, category and score
        return [.. difficulties.Select(difficulty => (difficulty.UserId, difficulty.Category, difficulty.Score))];
    }

    /// <summary>
    /// Reads an organization's selection as the rater reads it.
    /// </summary>
    /// <param name="organizationSlug">The <see cref="Organization.Slug"/> of the organization.</param>
    /// <returns>The selection.</returns>
    private Task<SelectionDto> SelectionAsync(string organizationSlug) =>
        // The selection, through the read service
        QueryValueAsync<IProblemSelectionService, SelectionDto>((_, selection) =>
            selection.GetSelectionAsync(organizationSlug, _raterId, Language.EN));
}

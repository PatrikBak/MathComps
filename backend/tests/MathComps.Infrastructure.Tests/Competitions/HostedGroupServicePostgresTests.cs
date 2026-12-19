using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Competitions;

/// <summary>
/// Integration tests for the group manifest: what it refuses before writing anything, what it registers for the
/// nodes it names, and what re-declaring a corrected one does to the group it already created.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class HostedGroupServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IHostedGroupService>(fixture)
{
    /// <summary>
    /// The season every seeded round sits in.
    /// </summary>
    private const int SeasonYear = 2026;

    /// <summary>
    /// How many problems the manifests announce, and how many each filled round is seeded with.
    /// </summary>
    private const int ProblemCount = 2;

    /// <summary>
    /// When the group closes, which is also when its problems come out.
    /// </summary>
    private static readonly DateTimeOffset _closesAt =
        new(2026, 10, 31, 22, 0, 0, TimeSpan.Zero);

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // What raises a node and a season the manifest names and the database has not met yet.
        services.AddCompetitionTreeWriter();

        // The service under test.
        services.AddScoped<IHostedGroupService, HostedGroupService>();
    }

    /// <summary>
    /// Verifies that a manifest writing its instants in a local offset is stored as the same instants.
    /// </summary>
    /// <remarks>
    /// Every other test here builds its instants in UTC, which is the only offset the provider accepts, so this
    /// is the one case covering the form the tool's README tells an author to write. The offset itself is not
    /// kept, and is not meant to be: what has to survive is the instant.
    /// </remarks>
    [Fact]
    public Task A_manifest_written_in_a_local_offset_keeps_its_instants() => RunTestAsync(async service =>
    {
        // The same window the other tests use, written the way an author in Bratislava would write it
        var opensAt = _closesAt.AddDays(-30).ToOffset(TimeSpan.FromHours(2));
        var closesAt = _closesAt.ToOffset(TimeSpan.FromHours(1));

        // Declared, which is where the provider would refuse a non-zero offset
        var declared = await service.DeclareAsync(
            Manifest("mathcomps-advanced-september") with { OpensAt = opensAt, ClosesAt = closesAt });

        // The group as it was stored
        var stored = await QueryValueAsync(context => context.HostedGroups
            .Where(group => group.Id == declared.GroupId)
            .Select(group => new { group.OpensAt, group.ClosesAt })
            .FirstAsync());

        // The same two instants, whatever offset each of them now reads in
        Assert.Equal(opensAt, stored.OpensAt);
        Assert.Equal(closesAt, stored.ClosesAt);
    });

    /// <summary>
    /// Verifies that a manifest naming its rounds creates the group and links exactly them.
    /// </summary>
    [Fact]
    public Task A_manifest_creates_the_group_and_links_its_rounds() => RunTestAsync(async service =>
    {
        // Declare it
        var outcome = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"));

        // Which put the group there
        Assert.True(outcome.Created);

        // Running both rounds
        Assert.Equal(2, outcome.RoundsLinked);

        // Both already full, so the group waits on nothing
        Assert.Equal(0, outcome.RoundsAwaitingProblems);

        // And the rounds now say which group they belong to
        Assert.Equal(
            2,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId == outcome.GroupId)));
    });

    /// <summary>
    /// Verifies that re-declaring under the same slug updates the group rather than creating a second one, and
    /// that a round dropped from the manifest is released rather than left claiming membership.
    /// </summary>
    [Fact]
    public Task Re_declaring_updates_the_group_and_releases_a_dropped_round() => RunTestAsync(async service =>
    {
        // The group as first authored
        var first = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"));

        // The same slug with one round taken out and a longer clock
        var second = await service.DeclareAsync(Manifest("mathcomps-advanced-september") with { ClockMinutes = 240 });

        // The same group, updated rather than replaced
        Assert.Equal(first.GroupId, second.GroupId);
        Assert.False(second.Created);

        // Only one group stands under the slug
        Assert.Equal(1, await QueryValueAsync(context => context.HostedGroups.CountAsync()));

        // The clock the corrected manifest set
        Assert.Equal(
            240,
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == first.GroupId)
                .Select(group => group.ClockMinutes)
                .FirstAsync()));

        // And the dropped round belongs to nothing again
        Assert.Equal(
            1,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId == first.GroupId)));
    });

    /// <summary>
    /// Verifies that a dry run answers what the real one would and writes nothing, which is what makes it worth
    /// running before a group is declared for real.
    /// </summary>
    [Fact]
    public Task A_dry_run_reports_what_it_would_do_and_writes_nothing() => RunTestAsync(async service =>
    {
        // The same manifest, run without writing
        var outcome = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"), dryRun: true);

        // Answered as the real run would answer it
        Assert.True(outcome.Created);
        Assert.Equal(2, outcome.RoundsLinked);
        Assert.Equal(0, outcome.RoundsAwaitingProblems);

        // With no group standing behind that answer
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));

        // And no round claiming membership of one
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId != null)));
    });

    /// <summary>
    /// Verifies that a dry run refuses a manifest the real declaration refuses, so a clean dry run is worth
    /// something.
    /// </summary>
    [Fact]
    public Task A_dry_run_refuses_a_manifest_the_declaration_would() => RunTestAsync(async service =>
        // A node the registry gives competitions below it, which no run may put a round on
        await Assert.ThrowsAsync<HostedRoundPathUnplaceableException>(
            () => service.DeclareAsync(
                Manifest("mathcomps-elementary-september", "mathcomps-intermediate"), dryRun: true)));

    /// <summary>
    /// Verifies that a manifest naming a node the registry gives competitions below it is refused. Such a node is
    /// where a group's categories hang, not a sitting anything runs, and the tool raises whatever a manifest names,
    /// so without this it would put a round on the container itself.
    /// </summary>
    [Fact]
    public Task A_node_carrying_competitions_below_it_is_refused() => RunTestAsync(async service =>
    {
        // A category, registered and labelled in every language, with the group's own sittings below it
        await Assert.ThrowsAsync<HostedRoundPathUnplaceableException>(
            () => service.DeclareAsync(Manifest("mathcomps-elementary-september", "mathcomps-intermediate")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a round outside the hosted part of the taxonomy is refused, so a group cannot claim rounds
    /// of somebody else's competition.
    /// </summary>
    [Fact]
    public Task A_round_outside_the_hosted_root_is_refused() => RunTestAsync(async service =>
        // An archive round, which no group runs. It carries no embargo either, so the check on that would throw
        // over the same manifest, and only the type tells the two refusals apart
        await Assert.ThrowsAsync<HostedRoundOutsideRootException>(
            () => service.DeclareAsync(Manifest("csmo-a-i"))));

    /// <summary>
    /// Verifies that a round of the proposals node is refused. The node sits under the hosted root, so a
    /// manifest can name it, and this check is the only thing standing between a group and a round of problems
    /// no competition runs.
    /// </summary>
    [Fact]
    public Task A_round_of_the_proposals_node_is_refused() => RunTestAsync(async service =>
    {
        // A node whose problems belong to nobody's competition, named as if one ran them
        await Assert.ThrowsAsync<HostedRoundUnderProposalsException>(
            () => service.DeclareAsync(Manifest("mathcomps-proposals")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a round at no level is refused in a group of several. The level is what tells a group's
    /// competitions apart, and everything reading one takes a missing level to mean the group's only
    /// competition, so a second round beside it would be one nobody could address.
    /// </summary>
    [Fact]
    public Task A_round_at_no_level_beside_others_is_refused() => RunTestAsync(async service =>
    {
        // A level's round, and one sitting outside the levels in the same group
        await Assert.ThrowsAsync<HostedRoundWithoutOwnLevelException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-september", "mathcomps-practice")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that two rounds at one level are refused in a group of several. A board and a grader's link name
    /// a competition by its level, so the second round would be one nobody could address.
    /// </summary>
    [Fact]
    public Task Two_rounds_at_one_level_are_refused() => RunTestAsync(async service =>
    {
        // Two months' rounds of one level in the same group
        await Assert.ThrowsAsync<HostedRoundWithoutOwnLevelException>(
            () => service.DeclareAsync(Manifest("mathcomps-intermediate-october", "mathcomps-intermediate-november")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a round whose embargo disagrees with the group's closing instant is refused. The embargo is
    /// what actually holds the problems back, so a group promising a date its rounds do not keep would publish
    /// them early or late with nothing saying so.
    /// </summary>
    [Fact]
    public Task A_round_whose_embargo_disagrees_is_refused() => RunTestAsync(async service =>
        // A manifest closing an hour after its rounds' problems come out
        await Assert.ThrowsAsync<HostedRoundEmbargoDisagreesException>(
            () => service.DeclareAsync(
                Manifest("mathcomps-advanced-september") with { ClosesAt = _closesAt.AddHours(1) })));

    /// <summary>
    /// Verifies that a group which never closes may hold a round that stays embargoed. Its problems are a
    /// rehearsal rather than archive material, and with no closing date there is none for an embargo to
    /// disagree with.
    /// </summary>
    [Fact]
    public Task A_group_that_never_closes_may_keep_its_problems_back() => RunTestAsync(async service =>
    {
        // A manifest naming no closing date, over a round whose problems are still held back
        var outcome = await service.DeclareAsync(Manifest("mathcomps-advanced-september") with { ClosesAt = null });

        // The round is linked rather than refused
        Assert.Equal(1, outcome.RoundsLinked);

        // The embargo the round carries
        var visibleSince = await QueryValueAsync(context => context.Rounds
            .Where(round => round.Competition.Path == "mathcomps-advanced-september")
            .Select(round => round.VisibleSince)
            .SingleAsync());

        // Left where the draft put it, the declaration having no closing date to hold it to
        Assert.Equal(_closesAt, visibleSince);
    });

    /// <summary>
    /// Verifies that a round holding a different number of problems than the group announces is refused. The card
    /// promises the announced number to everybody who reads it, and a draft that landed short would have a student
    /// spend their one entry on a paper nobody finished writing.
    /// </summary>
    [Fact]
    public Task A_round_of_the_wrong_size_is_refused() => RunTestAsync(async service =>
    {
        // One round holds three problems where the manifest announces two
        await Assert.ThrowsAsync<HostedRoundSizeDisagreesException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-september", "mathcomps-intermediate-september")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a round whose problems carry a statement in every language but no solution is refused.
    /// </summary>
    [Fact]
    public Task A_round_whose_problems_lack_a_solution_is_refused() => RunTestAsync(async service =>
    {
        // The round whose problems carry statements and no solutions
        await Assert.ThrowsAsync<HostedRoundProblemsIncompleteException>(
            () => service.DeclareAsync(Manifest("mathcomps-elementary-october")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a manifest naming a round nothing has raised yet creates it, along with the node it hangs
    /// off. This is what announcing a month ahead of its problems is: the taxonomy registers the node, and the
    /// one run puts the competition on the site with its dates, its clock and its size.
    /// </summary>
    [Fact]
    public Task A_manifest_raises_a_round_that_is_not_there_yet() => RunTestAsync(async service =>
    {
        // A node November's registration carries and no draft has ever raised
        var outcome = await service.DeclareAsync(Manifest("mathcomps-elementary-november"));

        // Which the declaration put there, running one round
        Assert.True(outcome.Created);
        Assert.Equal(1, outcome.RoundsLinked);

        // Empty, so the whole group is still waiting on its problems
        Assert.Equal(1, outcome.RoundsAwaitingProblems);

        // The node itself now stands
        Assert.Equal(
            1,
            await QueryValueAsync(context => context.Competitions
                .CountAsync(node => node.Path == "mathcomps-elementary-november")));

        // And the round hangs off it, embargoed until the group closes
        Assert.Equal(
            _closesAt,
            await QueryValueAsync(context => context.Rounds
                .Where(round => round.HostedGroupId == outcome.GroupId)
                .Select(round => round.VisibleSince)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that a group which never closes may raise a round of its own. It is the practice group's shape,
    /// and the only one where the manifest has no closing instant to embargo a new round to, so the round is held
    /// back by an instant that never arrives instead.
    /// </summary>
    [Fact]
    public Task A_group_that_never_closes_may_raise_a_round() => RunTestAsync(async service =>
    {
        // A node nothing has raised yet, under a manifest naming no closing date
        var outcome = await service.DeclareAsync(Manifest("mathcomps-elementary-november") with { ClosesAt = null });

        // Which the declaration put there
        Assert.Equal(1, outcome.RoundsLinked);

        // Embargoed past anything a reader will live to see, which is what keeps its problems out of the archive
        var visibleSince = await QueryValueAsync(context => context.Rounds
            .Where(round => round.HostedGroupId == outcome.GroupId)
            .Select(round => round.VisibleSince)
            .SingleAsync());

        Assert.True(visibleSince > DateTimeOffset.UtcNow.AddYears(1000));
    });

    /// <summary>
    /// Verifies that a round is dated the day the competition opens where its author sits, not the day that
    /// instant falls on in UTC. A window opening at local midnight is the previous evening in UTC, so reading
    /// the date off the stored instant would put every round on the site a day before it runs.
    /// </summary>
    [Fact]
    public Task A_round_is_dated_the_day_it_opens_where_it_is_written() => RunTestAsync(async service =>
    {
        // Midnight on the 16th in central Europe, which is the 15th at 23:00 UTC
        var outcome = await service.DeclareAsync(Manifest("mathcomps-elementary-november") with
        {
            OpensAt = new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.FromHours(1)),
            ClosesAt = new DateTimeOffset(2026, 11, 30, 23, 59, 59, TimeSpan.FromHours(1)),
        });

        // The day it opens on, not the day the instant lands on in UTC
        Assert.Equal(
            new DateOnly(2026, 11, 16),
            await QueryValueAsync(context => context.Rounds
                .Where(round => round.HostedGroupId == outcome.GroupId)
                .Select(round => round.Date)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that a group announced ahead of its problems may still have its window moved. The round carries
    /// the embargo this tool wrote for it and no draft owns it yet, so the dates go on being the manifest's to
    /// correct — without that the window would freeze the moment the group went on the site.
    /// </summary>
    [Fact]
    public Task An_announced_groups_window_may_still_move() => RunTestAsync(async service =>
    {
        // Announced on one window
        await service.DeclareAsync(Manifest("mathcomps-elementary-november"));

        // And corrected onto another, a day later at both ends
        var moved = Manifest("mathcomps-elementary-november") with
        {
            OpensAt = _closesAt.AddDays(-29),
            ClosesAt = _closesAt.AddDays(1),
        };
        var outcome = await service.DeclareAsync(moved);

        // Which the round it raised follows, rather than refusing over the embargo it wrote itself
        var round = await QueryValueAsync(context => context.Rounds
            .Where(candidate => candidate.HostedGroupId == outcome.GroupId)
            .Select(candidate => new { candidate.Date, candidate.VisibleSince })
            .SingleAsync());

        Assert.Equal(moved.ClosesAt, round.VisibleSince);
        Assert.Equal(DateOnly.FromDateTime(moved.OpensAt.DateTime), round.Date);
    });

    /// <summary>
    /// Verifies that a round holding problems keeps the embargo its draft gave it. From the moment a draft lands
    /// it owns that instant, and the problems really are held back by it, so a manifest promising a different
    /// closing date is promising one the problems would not keep.
    /// </summary>
    [Fact]
    public Task A_filled_rounds_embargo_still_holds_the_manifest_to_it() => RunTestAsync(async service =>
        // A round a draft filled, under a manifest closing an hour off its embargo
        await Assert.ThrowsAsync<HostedRoundEmbargoDisagreesException>(
            () => service.DeclareAsync(Manifest("mathcomps-elementary-september", "mathcomps-advanced-september") with
            {
                ClosesAt = _closesAt.AddHours(1),
            })));

    /// <summary>
    /// Verifies that a dry run over a round nothing has raised yet leaves the database as it found it. Raising a
    /// node saves each generation before descending into the next, so those rows land long before the save the
    /// dry run skips: only the transaction takes them back out again.
    /// </summary>
    [Fact]
    public Task A_dry_run_raising_a_round_writes_nothing() => RunTestAsync(async service =>
    {
        // A node no draft has ever raised, run without writing
        var outcome = await service.DeclareAsync(Manifest("mathcomps-elementary-november"), dryRun: true);

        // Which the run reports it would have created
        Assert.True(outcome.Created);
        Assert.Equal(1, outcome.RoundsLinked);

        // And the node the walk saved on its way down is gone again
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.Competitions
                .CountAsync(node => node.Path == "mathcomps-elementary-november")));

        // As is the group, and the round it would have run
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.Competition.Path == "mathcomps-elementary-november")));
    });

    /// <summary>
    /// Verifies that a round in a season the database has not met yet raises the season too. A group is announced
    /// the day its dates are decided, so the first manifest of a school year arrives before anything else in it.
    /// </summary>
    [Fact]
    public Task A_manifest_raises_a_season_that_is_not_there_yet() => RunTestAsync(async service =>
    {
        // The same node, a year on from every season the seed placed
        var outcome = await service.DeclareAsync(Manifest("mathcomps-elementary-november") with
        {
            Rounds = [HostedNames.Round("mathcomps-elementary-november", SeasonYear + 1)],
        });

        // The season now stands
        Assert.Equal(
            1,
            await QueryValueAsync(context => context.Seasons
                .CountAsync(season => season.StartYear == SeasonYear + 1)));

        // And the round the group runs sits in it rather than in the one the seed placed
        Assert.Equal(
            SeasonYear + 1,
            await QueryValueAsync(context => context.Rounds
                .Where(round => round.HostedGroupId == outcome.GroupId)
                .Select(round => round.Season.StartYear)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that a path directly under the hosted root which the taxonomy does not list is refused, since the
    /// root lists all its children and the database places none of them. Listing one is a code change, so this is
    /// the author's to fix before the tool can do anything at all with it.
    /// </summary>
    [Fact]
    public Task A_path_the_registry_does_not_carry_is_refused() => RunTestAsync(async service =>
    {
        // Under the hosted root, so it clears the manifest's own checks, and registered nowhere
        await Assert.ThrowsAsync<HostedRoundPathUnplaceableException>(
            () => service.DeclareAsync(Manifest("mathcomps-nonesuch")));

        // And nothing was written, the node included
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.Competitions
                .CountAsync(node => node.Path == "mathcomps-nonesuch")));
    });

    /// <summary>
    /// Verifies that a round whose draft landed short of the announced size is refused. This is the direction
    /// announcing ahead actually produces: the empty round is fine and the full one is fine, and the way a real
    /// month goes wrong is a draft that lands three of the four problems it promised.
    /// </summary>
    [Fact]
    public Task A_round_that_landed_short_is_refused() => RunTestAsync(async service =>
    {
        // One problem where the manifest announces two
        await Assert.ThrowsAsync<HostedRoundSizeDisagreesException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-october")));

        // And nothing was written
        Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a group stands over a round holding nothing, which is what announcing one ahead of its
    /// problems looks like. The dates, the clock and the size go on the site the moment they are decided; the
    /// problems land later, and <see cref="A_round_of_the_wrong_size_is_refused"/> is what catches a draft that
    /// lands short of what was announced.
    /// </summary>
    [Fact]
    public Task A_group_stands_before_its_problems_land() => RunTestAsync(async service =>
    {
        // A round the draft placed with no problems under it
        var outcome = await service.DeclareAsync(Manifest("mathcomps-intermediate-october"));

        // Which put the group there anyway
        Assert.True(outcome.Created);

        // Announcing the size the manifest names rather than the nothing the round holds
        Assert.Equal(ProblemCount, outcome.ProblemCount);

        // And saying the round is still to be filled
        Assert.Equal(1, outcome.RoundsAwaitingProblems);

        // The group carries the announced size, which is what the card reads
        Assert.Equal(
            ProblemCount,
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == outcome.GroupId)
                .Select(group => group.ProblemCount)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that a group runs a filled round beside ones still waiting, and counts every one it waits on.
    /// This is the state a real month spends most of its time in, since the drafts land one category at a time,
    /// and the count is what tells the author how much of the month is still to come.
    /// </summary>
    [Fact]
    public Task A_group_may_run_a_filled_round_beside_empty_ones() => RunTestAsync(async service =>
    {
        // One category authored, two still to come
        var outcome = await service.DeclareAsync(Manifest(
            "mathcomps-advanced-september", "mathcomps-intermediate-october", "mathcomps-elementary-november"));

        // All three run in the group
        Assert.Equal(3, outcome.RoundsLinked);

        // And it waits on both of the empty ones, not merely on there being some
        Assert.Equal(2, outcome.RoundsAwaitingProblems);
    });

    /// <summary>
    /// Verifies that a dry run over a group that already stands leaves it alone. Every other field is written by
    /// assignment onto a tracked row, so nothing but the absent save keeps a dry run out of the database, and the
    /// create-path dry run cannot notice that: there is no row there to be spoiled.
    /// </summary>
    [Fact]
    public Task A_dry_run_over_a_standing_group_writes_nothing() => RunTestAsync(async service =>
    {
        // The group as it really stands
        var outcome = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"));

        // A moved clock over a dropped round, run without writing
        await service.DeclareAsync(
            Manifest("mathcomps-elementary-september") with { ClockMinutes = 240 }, dryRun: true);

        // The clock the group was declared with, which the dry run assigned over on the tracked row
        Assert.Equal(
            180,
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == outcome.GroupId)
                .Select(group => group.ClockMinutes)
                .SingleAsync()));

        // And the round the dry run's manifest dropped is still one the group runs
        Assert.Equal(
            2,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId == outcome.GroupId)));
    });

    /// <summary>
    /// Verifies that re-declaring a group nobody has entered may resize it. The size is the manifest's until an
    /// entry is spent on it, so correcting a month that was announced at the wrong number is one more run.
    /// </summary>
    [Fact]
    public Task An_unentered_groups_size_may_be_corrected() => RunTestAsync(async service =>
    {
        // Announced over a round still holding nothing
        var announced = await service.DeclareAsync(Manifest("mathcomps-intermediate-october"));

        // Re-announced at a different size
        await service.DeclareAsync(Manifest("mathcomps-intermediate-october") with { ProblemCount = 5 });

        // Which the group now carries
        Assert.Equal(
            5,
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == announced.GroupId)
                .Select(group => group.ProblemCount)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that filling an announced round afterwards leaves the group exactly as it stood. This is the pair
    /// of runs a real month takes: declare it the day the dates are set, apply the drafts once the problems are
    /// picked, declare again to check they match.
    /// </summary>
    [Fact]
    public Task Re_declaring_once_the_problems_land_changes_nothing() => RunTestAsync(async service =>
    {
        // Announced while its round holds nothing
        var announced = await service.DeclareAsync(Manifest("mathcomps-intermediate-october"));

        // The problems landing on it, the way applying its draft would
        await QueryAsync(async context =>
        {
            // The round that was announced empty
            var round = await context.Rounds
                .SingleAsync(candidate => candidate.Competition.Path == "mathcomps-intermediate-october");

            // Filled to exactly what the group announced
            SeedProblems(context, round, "mathcomps-intermediate-october", ProblemCount, withSolutions: true);
            await context.SaveChangesAsync();
        });

        // The same manifest run a second time
        var redeclared = await service.DeclareAsync(Manifest("mathcomps-intermediate-october"));

        // Which updated the group it already put there rather than adding a second
        Assert.False(redeclared.Created);
        Assert.Equal(announced.GroupId, redeclared.GroupId);

        // And now has nothing left to wait for
        Assert.Equal(0, redeclared.RoundsAwaitingProblems);

        // The round the first run linked is still the one it runs, having been released and re-linked in between
        Assert.Equal(
            1,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId == redeclared.GroupId)));
    });

    /// <summary>
    /// Verifies that a group students have entered will not have its terms moved under them. A clock is read off
    /// the group, so shortening it expires an entry already running, and a moved window shuts a competition
    /// somebody is sitting.
    /// </summary>
    [Fact]
    public Task An_entered_groups_terms_can_no_longer_be_changed() => RunTestAsync(async service =>
    {
        // The group as declared
        var declared = await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // One student's entry into the group
        await SeedEntryAsync(declared.GroupId);

        // The same manifest with a shorter clock
        await Assert.ThrowsAsync<HostedGroupTermsLockedException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-september") with { ClockMinutes = 30 }));

        // And the clock the student is sitting still stands
        Assert.Equal(
            180,
            await QueryValueAsync(context => context.HostedGroups
                .Where(group => group.Id == declared.GroupId)
                .Select(group => group.ClockMinutes)
                .FirstAsync()));
    });

    /// <summary>
    /// Verifies that re-running an unchanged manifest over an entered group is still allowed, which is what keeps
    /// <see cref="An_entered_groups_terms_can_no_longer_be_changed"/> about moving the terms rather than about
    /// touching the group at all.
    /// </summary>
    [Fact]
    public Task An_entered_group_may_be_declared_again_on_the_same_terms() => RunTestAsync(async service =>
    {
        // The group as declared
        var declared = await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // One student's entry into the group
        await SeedEntryAsync(declared.GroupId);

        // The same manifest again
        var again = await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // Which lands on the group already there
        Assert.Equal(declared.GroupId, again.GroupId);
        Assert.False(again.Created);
    });

    /// <summary>
    /// Verifies that a group a selection board was finalized into cannot be declared again, not even on the same
    /// terms. The board reads its papers off the group's rounds, so a manifest releasing one would strand a paper,
    /// and send its problems to the archive once the group closes.
    /// </summary>
    [Fact]
    public Task A_group_a_board_was_finalized_into_cannot_be_declared_again() => RunTestAsync(async service =>
    {
        // The group as declared
        var declared = await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // A selection board finalized into it
        await SeedBoardAsync(declared.GroupId, isFinalized: true);

        // The same manifest again is refused
        await Assert.ThrowsAsync<HostedGroupBoardFinalizedException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-september")));
    });

    /// <summary>
    /// Verifies that a group a selection board only picks for can still be declared. A draft holds its problems in
    /// its own slots, so the group's rounds stay the manifest's to change until the board is finalized.
    /// </summary>
    [Fact]
    public Task A_group_a_draft_picks_for_can_be_declared_again() => RunTestAsync(async service =>
    {
        // The group as declared
        var declared = await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // A draft picking for it
        await SeedBoardAsync(declared.GroupId, isFinalized: false);

        // The group declared again, now running a second round
        var again = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"));

        // Which lands on the group already there
        Assert.Equal(declared.GroupId, again.GroupId);
    });

    /// <summary>
    /// Verifies that a round somebody has entered cannot be dropped. Releasing it closes its problems to
    /// everybody, both the area and the defense target guard requiring a hosted round, so the student loses what
    /// they paid for.
    /// </summary>
    [Fact]
    public Task A_round_students_have_entered_cannot_be_dropped() => RunTestAsync(async service =>
    {
        // The group as declared, running two rounds
        var declared = await service.DeclareAsync(
            Manifest("mathcomps-elementary-september", "mathcomps-advanced-september"));

        // One student's entry into the group's last round, which is mathcomps-advanced
        await SeedEntryAsync(declared.GroupId);

        // A corrected manifest without it
        await Assert.ThrowsAsync<HostedEnteredRoundDroppedException>(
            () => service.DeclareAsync(Manifest("mathcomps-elementary-september")));

        // And the group still runs both
        Assert.Equal(
            2,
            await QueryValueAsync(context => context.Rounds
                .CountAsync(round => round.HostedGroupId == declared.GroupId)));
    });

    /// <summary>
    /// Verifies that a round another group already runs is refused. The lookup finds a round by its node and its
    /// season, neither of which says who runs it, so without this a second manifest naming the same round would
    /// take it, and the clocks running against the group it left would be read off the group it landed in.
    /// </summary>
    [Fact]
    public Task A_round_another_group_already_runs_is_refused() => RunTestAsync(async service =>
    {
        // The group that has the round
        await service.DeclareAsync(Manifest("mathcomps-advanced-september"));

        // A second manifest reaching for the same one
        await Assert.ThrowsAsync<HostedRoundRunByAnotherGroupException>(
            () => service.DeclareAsync(Manifest("mathcomps-advanced-september") with { Slug = "mc-2026-3-fixed" }));

        // And only the group that declared it stands
        Assert.Equal(1, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
    });

    /// <summary>
    /// Verifies that a manifest raises a node no taxonomy file lists, and registers the names it gives it, so a group
    /// of a new competition goes on the site with no change to the code. The node takes the slot after the ones
    /// already under the special competitions.
    /// </summary>
    [Fact]
    public Task A_manifest_registers_the_names_of_a_node_nothing_listed_before() => RunTestAsync(async service =>
    {
        // A competition no file lists, under the special competitions
        var outcome = await service.DeclareAsync(Manifest("mathcomps-special-county_a"));

        // The run says it registered that node, which is how a mistyped path gets noticed
        Assert.Equal(["mathcomps-special-county_a"], outcome.NodesRegistered);

        // The taxonomy as it stands now
        var registry = await ReadRegistryAsync();

        // The names the manifest wrote for the node
        var names = HostedNames.For("mathcomps-special-county_a");

        // Named in every language as written, and addressed by those names
        Assert.All(Enum.GetValues<Language>(), language =>
        {
            Assert.Equal(names[language].ShortName, registry.GetNodeShortName(language, "mathcomps-special-county_a"));
            Assert.Equal(
                "mathcomps-special-county_a", registry.FindNodePathByUrlSlug(names[language].UrlSlug!));
        });

        // And described, as a competition under the special competitions has to be
        Assert.Equal(
            names.ToDictionary(named => named.Key, named => named.Value.Description!),
            registry.GetNodeDescriptions("mathcomps-special-county_a"));

        // The node as stored
        var node = await QueryValueAsync(context => context.Competitions
            .Where(competition => competition.Path == "mathcomps-special-county_a")
            .Select(competition => new { ParentPath = competition.Parent!.Path, competition.SortOrder })
            .SingleAsync());

        // It stands under the special competitions, in their first slot
        Assert.Equal("mathcomps-special", node.ParentPath);
        Assert.Equal(1, node.SortOrder);
    });

    /// <summary>
    /// Verifies that a second competition under the special competitions takes the slot after the first.
    /// </summary>
    [Fact]
    public Task A_second_node_under_the_same_parent_takes_the_next_slot() => RunTestAsync(async service =>
    {
        // A first competition, in a group of its own
        await service.DeclareAsync(Manifest("mathcomps-special-county_a"));

        // And a second one, in another group
        await service.DeclareAsync(Manifest("mathcomps-special-school_bc") with { Slug = "mc-2026-4" });

        // Each in the slot its turn gave it
        Assert.Equal(
            [("mathcomps-special-county_a", 1), ("mathcomps-special-school_bc", 2)],
            (await QueryValueAsync(context => context.Competitions
                .Where(competition => competition.Parent!.Path == "mathcomps-special")
                .OrderBy(competition => competition.SortOrder)
                .Select(competition => new { competition.Path, competition.SortOrder })
                .ToListAsync())).Select(node => (node.Path, node.SortOrder)));
    });

    /// <summary>
    /// Verifies that a new competition takes the slot after the highest one under its parent, so a gap in the
    /// numbering does not hand the newcomer a slot a sibling already holds.
    /// </summary>
    [Fact]
    public Task A_node_takes_the_slot_after_the_highest_one_under_its_parent() => RunTestAsync(async service =>
    {
        // A first competition under the special competitions
        await service.DeclareAsync(Manifest("mathcomps-special-county_a"));

        // And a second one
        await service.DeclareAsync(Manifest("mathcomps-special-school_bc") with { Slug = "mc-2026-4" });

        // The second moved up a slot, so the numbering has a gap
        await QueryValueAsync(context => context.Competitions
            .Where(competition => competition.Path == "mathcomps-special-school_bc")
            .ExecuteUpdateAsync(setters => setters.SetProperty(competition => competition.SortOrder, 3)));

        // A third competition
        await service.DeclareAsync(Manifest("mathcomps-special-region_c") with { Slug = "mc-2026-5" });

        // It sits after the one in the third slot
        Assert.Equal(
            4,
            await QueryValueAsync(context => context.Competitions
                .Where(competition => competition.Path == "mathcomps-special-region_c")
                .Select(competition => competition.SortOrder)
                .SingleAsync()));
    });

    /// <summary>
    /// Verifies that declaring a group again sets every text of its nodes to what the manifest writes, and registers
    /// nothing the first run did not.
    /// </summary>
    [Fact]
    public Task Re_declaring_sets_the_names_as_the_manifest_now_writes_them() => RunTestAsync(async service =>
    {
        // The group as first authored
        await service.DeclareAsync(Manifest("mathcomps-special-county_a"));

        // The same group with everything its English node says rewritten
        var corrected = Manifest("mathcomps-special-county_a");
        corrected = corrected with
        {
            Rounds =
            [
                Changing(
                    corrected.Rounds[0],
                    Language.EN,
                    node => node with
                    {
                        ShortName = "County A",
                        FullName = "Preparation for county A",
                        UrlSlug = "county-a-prep",
                        Description = "Words for the county round.",
                    }),
            ],
        };

        // Declared again as corrected
        var redeclared = await service.DeclareAsync(corrected);

        // The taxonomy as it stands now
        var registry = await ReadRegistryAsync();

        // Every text the manifest now carries
        Assert.Equal("County A", registry.GetNodeShortName(Language.EN, "mathcomps-special-county_a"));
        Assert.Equal("Preparation for county A", registry.GetNodeFullName(Language.EN, "mathcomps-special-county_a"));
        Assert.Equal("mathcomps-special-county_a", registry.FindNodePathByUrlSlug("county-a-prep"));
        Assert.Equal(
            "Words for the county round.",
            registry.GetNodeDescriptions("mathcomps-special-county_a")?[Language.EN]);

        // The node was registered by the first run, so the second has nothing to register
        Assert.Empty(redeclared.NodesRegistered);

        // One text per language, however many times the group was declared
        Assert.Equal(
            Enum.GetValues<Language>().Length,
            await QueryValueAsync(context => context.CompetitionTexts
                .CountAsync(text => text.CompetitionPath == "mathcomps-special-county_a")));
    });

    /// <summary>
    /// Verifies that a dry run stores none of the names and registers no node.
    /// </summary>
    [Fact]
    public Task A_dry_run_leaves_the_names_alone() => RunTestAsync(async service =>
    {
        // A dry run of a competition the taxonomy has never met
        await service.DeclareAsync(Manifest("mathcomps-special-county_a"), dryRun: true);

        // No text and no node came of it
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.CompetitionTexts
                .CountAsync(text => text.CompetitionPath == "mathcomps-special-county_a")));
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.Competitions
                .CountAsync(competition => competition.Path == "mathcomps-special-county_a")));
    });

    /// <summary>
    /// Verifies that one node may hold the same URL name in two languages, since it is the same link to the same
    /// competition, and that the link resolves to it.
    /// </summary>
    [Fact]
    public Task A_node_may_hold_one_url_name_in_two_languages() => RunTestAsync(async service =>
    {
        // A competition declared the usual way
        var manifest = Manifest("mathcomps-special-county_a");

        // Its Slovak URL name
        var shared = manifest.Rounds[0].Names[Language.SK].UrlSlug;

        // And the Czech one set to it
        manifest = manifest with
        {
            Rounds = [Changing(manifest.Rounds[0], Language.CS, node => node with { UrlSlug = shared })],
        };

        // Declared without complaint
        await service.DeclareAsync(manifest);

        // And the name leads to the competition
        Assert.Equal("mathcomps-special-county_a", (await ReadRegistryAsync()).FindNodePathByUrlSlug(shared!));
    });

    /// <summary>
    /// Verifies that a URL name another competition has is refused, and that the refusal leaves the names of the
    /// manifest's own nodes unwritten.
    /// </summary>
    [Fact]
    public Task A_url_name_another_node_has_is_refused() => RunTestAsync(async service =>
    {
        // A competition declared, which holds its URL names
        var first = Manifest("mathcomps-special-county_a");
        await service.DeclareAsync(first);

        // Another competition wanting the first one's Czech name
        var second = Manifest("mathcomps-special-school_bc") with { Slug = "mc-2026-4" };
        var taken = first.Rounds[0].Names[Language.CS].UrlSlug;
        second = second with
        {
            Rounds = [Changing(second.Rounds[0], Language.CS, node => node with { UrlSlug = taken })],
        };

        // Refused
        await Assert.ThrowsAsync<HostedRoundUrlSlugClaimedException>(() => service.DeclareAsync(second));

        // And the second competition was registered nowhere
        Assert.Equal(
            0,
            await QueryValueAsync(context => context.CompetitionTexts
                .CountAsync(text => text.CompetitionPath == "mathcomps-special-school_bc")));
    });

    /// <summary>
    /// Verifies that a path the taxonomy has no room for is refused however fully the manifest names it, and registers
    /// nothing. The paths are one under a sitting, one under a mistyped parent, and the special competitions' own node.
    /// </summary>
    /// <param name="competitionPath">The path the manifest names, named in full.</param>
    [Theory]
    [InlineData("mathcomps-practice-extra")]
    [InlineData("mathcomps-specal-county_a")]
    [InlineData("mathcomps-special")]
    public Task A_node_the_taxonomy_leaves_no_room_for_is_refused_and_registers_nothing(string competitionPath) =>
        RunTestAsync(async service =>
        {
            // Refused as a node nothing can be placed on
            await Assert.ThrowsAsync<HostedRoundPathUnplaceableException>(
                () => service.DeclareAsync(Manifest(competitionPath)));

            // The texts the database holds for that path
            var stored = await QueryValueAsync(context => context.CompetitionTexts
                .Where(text => text.CompetitionPath == competitionPath)
                .ToListAsync());

            // None is one the manifest wrote, since its names carry their path
            Assert.DoesNotContain(stored, text => text.ShortName.Contains(competitionPath));

            // And no group came of it either
            Assert.Equal(0, await QueryValueAsync(context => context.HostedGroups.CountAsync()));
        });

    /// <summary>
    /// Verifies that a manifest the group cannot run on is refused as a manifest fault, whether a field it needs
    /// is absent, a name it gives will not do, or the window it names cannot be met. A field the JSON never named
    /// reads back as a blank rather than as a complaint, so nothing but these checks tells an author which line to
    /// fix.
    /// </summary>
    /// <param name="field">
    /// The fault the manifest carries, as the line it leaves out, the name it spoils or the window it breaks.
    /// </param>
    /// <param name="expected">The refusal the declaration has to throw for the manifest.</param>
    [Theory]
    [InlineData("slug", typeof(HostedGroupSlugMissingException))]
    [InlineData("opensAt", typeof(HostedGroupOpensAtMissingException))]
    [InlineData("clock", typeof(HostedGroupClockMissingException))]
    [InlineData("problems", typeof(HostedGroupProblemCountMissingException))]
    [InlineData("rounds", typeof(HostedGroupRoundsMissingException))]
    [InlineData("competitionPath", typeof(HostedRoundPathMissingException))]
    [InlineData("seasonYear", typeof(HostedRoundSeasonYearMissingException))]
    [InlineData("before it opens", typeof(HostedGroupClosesBeforeOpensException))]
    [InlineData("names", typeof(HostedRoundNamesMissingException))]
    [InlineData("a language", typeof(HostedRoundNamesMissingException))]
    [InlineData("a short name", typeof(HostedRoundShortNameBlankException))]
    [InlineData("a full name", typeof(HostedRoundFullNameBlankException))]
    [InlineData("a urlSlug", typeof(HostedRoundUrlSlugBlankException))]
    [InlineData("a urlSlug no URL can carry", typeof(HostedRoundUrlSlugMalformedException))]
    [InlineData("a description under special", typeof(HostedRoundDescriptionMissingException))]
    [InlineData("a description in some languages", typeof(HostedRoundDescriptionMissingException))]
    [InlineData("a urlSlug two rounds want", typeof(HostedRoundUrlSlugClaimedException))]
    public Task A_manifest_the_group_cannot_run_on_is_refused(string field, Type expected) =>
        RunTestAsync(async service =>
        {
            // Declare the manifest as the reader would hand it over with that fault
            var thrown = await Record.ExceptionAsync(() => service.DeclareAsync(Without(field)));

            // Refused for the fault the manifest carries
            Assert.IsType(expected, thrown);
        });

    /// <summary>
    /// The manifest with one fault in it: a field blanked the way a reader blanks one the JSON never named, a
    /// window that cannot be met, or a name spoiled.
    /// </summary>
    /// <param name="field">Which fault to put in.</param>
    /// <returns>The manifest carrying that fault.</returns>
    private static HostedGroupManifest Without(string field)
    {
        // The manifest every case starts from.
        var manifest = Manifest("mathcomps-advanced-september");

        // A round under the special competitions, which have to say what they are.
        var special = HostedNames.Round("mathcomps-special-county_a", SeasonYear);

        // A second round, for the two to want one URL name
        var other = HostedNames.Round("mathcomps-intermediate-september", SeasonYear);

        // The URL name the first round has in Czech
        var taken = manifest.Rounds[0].Names[Language.CS].UrlSlug;

        // One fault per case: a field blanked, a window that cannot be met, or a name spoiled.
        return field switch
        {
            "slug" => manifest with { Slug = null! },
            "opensAt" => manifest with { OpensAt = default },
            "clock" => manifest with { ClockMinutes = 0 },
            "problems" => manifest with { ProblemCount = 0 },
            "rounds" => manifest with { Rounds = null! },
            "competitionPath" => manifest with
            {
                Rounds = [new HostedGroupRoundRef(null!, SeasonYear, HostedNames.For("mathcomps-advanced-september"))],
            },
            "seasonYear" => manifest with { Rounds = [HostedNames.Round("mathcomps-advanced-september", 0)] },
            "before it opens" => manifest with { ClosesAt = _closesAt.AddYears(-5) },
            "names" => manifest with { Rounds = [manifest.Rounds[0] with { Names = null! }] },
            "a language" => manifest with { Rounds = [Omitting(manifest.Rounds[0], Language.EN)] },
            "a short name" => manifest with
            {
                Rounds = [Changing(manifest.Rounds[0], Language.CS, node => node with { ShortName = " " })],
            },
            "a full name" => manifest with
            {
                Rounds = [Changing(manifest.Rounds[0], Language.CS, node => node with { FullName = " " })],
            },
            "a urlSlug" => manifest with
            {
                Rounds = [Changing(manifest.Rounds[0], Language.SK, node => node with { UrlSlug = null })],
            },
            "a urlSlug no URL can carry" => manifest with
            {
                Rounds = [Changing(manifest.Rounds[0], Language.SK, node => node with { UrlSlug = "Príprava A" })],
            },
            "a description under special" => Manifest("mathcomps-special-county_a") with
            {
                Rounds =
                [
                    special with
                    {
                        Names = special.Names.ToDictionary(
                            named => named.Key, named => named.Value with { Description = null }),
                    },
                ],
            },
            "a description in some languages" => manifest with
            {
                Rounds = [Changing(manifest.Rounds[0], Language.EN, node => node with { Description = "Words" })],
            },
            "a urlSlug two rounds want" => Manifest("mathcomps-advanced-september", "mathcomps-intermediate-september")
                with
            {
                Rounds = [manifest.Rounds[0], Changing(other, Language.CS, node => node with { UrlSlug = taken })],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown manifest field."),
        };
    }

    /// <summary>
    /// A round with what one language says about its node changed.
    /// </summary>
    /// <param name="round">The round to start from.</param>
    /// <param name="language">The language whose names change.</param>
    /// <param name="change">Turns what the language says into what it should say.</param>
    /// <returns>The round, its other languages as they were.</returns>
    private static HostedGroupRoundRef Changing(
        HostedGroupRoundRef round, Language language, Func<LocalizedNode, LocalizedNode> change) =>
        round with
        {
            Names = new Dictionary<Language, LocalizedNode>(round.Names) { [language] = change(round.Names[language]) },
        };

    /// <summary>
    /// A round whose node is not named in one language.
    /// </summary>
    /// <param name="round">The round to start from.</param>
    /// <param name="language">The language to leave out.</param>
    /// <returns>The round, its other languages as they were.</returns>
    private static HostedGroupRoundRef Omitting(HostedGroupRoundRef round, Language language) =>
        round with { Names = round.Names.Where(named => named.Key != language).ToDictionary() };

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The season every round below sits in.
        var season = new Season
        {
            Id = Guid.NewGuid(),
            StartYear = SeasonYear,
            EditionNumber = Season.EditionFromStartYear(SeasonYear),
        };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off, and an archive one to test the boundary with.
        CompetitionTreeSeed.Root(context, "mathcomps", 100);
        CompetitionTreeSeed.Root(context, "csmo", 101);

        // Two rounds of the same size, embargoed to the instant the manifest closes at.
        SeedRound(context, season, "mathcomps-elementary-september", _closesAt, problems: 2);
        SeedRound(context, season, "mathcomps-advanced-september", _closesAt, problems: 2);

        // A round of a different size, for the disagreement the declaration has to catch.
        SeedRound(context, season, "mathcomps-intermediate-september", _closesAt, problems: 3);

        // A round whose problems were never given solutions, so it is not ready to be argued.
        SeedRound(context, season, "mathcomps-elementary-october", _closesAt, problems: 2, withSolutions: false);

        // A round the draft placed with no problems under it.
        SeedRound(context, season, "mathcomps-intermediate-october", _closesAt, problems: 0);

        // A round whose draft landed one short of what a group announces.
        SeedRound(context, season, "mathcomps-advanced-october", _closesAt, problems: ProblemCount - 1);

        // A second round nobody has authored yet, so a group can wait on more than one of them.
        SeedRound(context, season, "mathcomps-intermediate-november", _closesAt, problems: 0);

        // An archive round, which no group may claim.
        SeedRound(context, season, "csmo-a-i", visibleSince: null, problems: 2);

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The manifest under test, naming whichever rounds a case needs and announcing what the seeded rounds hold.
    /// </summary>
    /// <param name="competitionPaths">The nodes its rounds hang off.</param>
    /// <returns>The manifest.</returns>
    private static HostedGroupManifest Manifest(params string[] competitionPaths) =>
        new(
            "mc-2026-3",
            _closesAt.AddDays(-30),
            _closesAt,
            ClockMinutes: 180,
            AllowsReentry: false,
            ProblemCount,
            [.. competitionPaths.Select(path => HostedNames.Round(path, SeasonYear))]);

    /// <summary>
    /// Seeds a selection board of the MathComps organization picking for a group.
    /// </summary>
    /// <param name="groupId">The group the board picks for.</param>
    /// <param name="isFinalized"><inheritdoc cref="SelectionBoard.IsFinalized" path="/summary"/></param>
    /// <returns>A task that completes once the board is written.</returns>
    private Task SeedBoardAsync(Guid groupId, bool isFinalized) =>
        // The board, written
        QueryAsync(async context =>
        {
            // The group, tracked
            var group = await context.HostedGroups.SingleAsync(candidate => candidate.Id == groupId);

            // The board picking for it, finalized or not
            SelectionSeed.NewBoard(context, group, "September").IsFinalized = isFinalized;

            // Written
            await context.SaveChangesAsync();
        });

    /// <summary>
    /// Spends one student's entry into one of a group's rounds, which is what makes its terms no longer the
    /// manifest's to move.
    /// </summary>
    /// <param name="groupId">The group whose last round is entered.</param>
    private Task SeedEntryAsync(Guid groupId) => QueryAsync(async context =>
    {
        // The student holding the entry, under a name short enough for its column and unique enough for two
        // students to coexist.
        var userId = Guid.CreateVersion7();
        var name = $"s{userId:N}"[..12];

        // The student row.
        context.Users.Add(new User { Id = userId, ExternalId = $"ext-{userId:N}", Username = name });

        // The last of the group's rounds, which the seeded ids make mathcomps-advanced-september wherever a
        // case names two.
        var roundId = await context.Rounds
            .Where(round => round.HostedGroupId == groupId)
            .OrderBy(round => round.Id)
            .Select(round => round.Id)
            .LastAsync();

        // The entry itself.
        context.HostedEntries.Add(new HostedEntry
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            RoundId = roundId,
            StartedAt = DateTimeOffset.UtcNow,
        });

        // Submit changes
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Tracks one round with the problems it holds.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="season">The season the round sits in.</param>
    /// <param name="competitionPath">The node the round hangs off.</param>
    /// <param name="visibleSince"><inheritdoc cref="Round.VisibleSince" path="/summary"/></param>
    /// <param name="problems">How many problems the round holds.</param>
    /// <param name="withSolutions"><inheritdoc cref="SeedProblems" path="/param[@name='withSolutions']"/></param>
    private static void SeedRound(
        MathCompsDbContext context, Season season, string competitionPath, DateTimeOffset? visibleSince,
        int problems, bool withSolutions = true)
    {
        // The round itself, under the deepest node its path names.
        var round = new Round
        {
            Id = Guid.CreateVersion7(),
            CompetitionId = CompetitionTreeSeed.Chain(context, competitionPath).Id,
            SeasonId = season.Id,
            Date = new DateOnly(2026, 10, 1),
            VisibleSince = visibleSince,
        };
        context.Rounds.Add(round);

        // What it holds, which for an announced-ahead round is nothing.
        SeedProblems(context, round, competitionPath, problems, withSolutions);
    }

    /// <summary>
    /// Tracks the problems one round holds, each written in every language the site is read in.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="round">The round they hang off.</param>
    /// <param name="competitionPath">The node the round hangs off, which is what names each problem's slug.</param>
    /// <param name="problems">How many to write.</param>
    /// <param name="withSolutions">
    /// Whether they carry a solution as well as a statement in every language, which is what a group needs of
    /// them. False leaves the solutions out, for the case about a round that is not ready.
    /// </param>
    private static void SeedProblems(
        MathCompsDbContext context, Round round, string competitionPath, int problems, bool withSolutions)
    {
        // Its problems, given solutions as well as statements unless a case is about a round short of them.
        for (var number = 1; number <= problems; number += 1)
        {
            // The problem row.
            var problem = new Problem
            {
                Id = Guid.CreateVersion7(),
                RoundId = round.Id,
                Number = number,
                Slug = $"{competitionPath}-{number}",
            };
            context.Problems.Add(problem);

            // What a group needs of a problem: a statement to serve, and a solution for the examiner to argue
            // against. A round a case wants short of that keeps only its statements.
            var documentTypes = withSolutions
                ? new[] { DocumentType.Statement, DocumentType.Solution }
                : [DocumentType.Statement];

            // Written in every language the site is read in, which is what the declaration counts.
            foreach (var language in Enum.GetValues<Language>())
            {
                // One row per kind, in that language.
                foreach (var documentType in documentTypes)
                {
                    // The text itself, named after what it is so a wrong one reads as wrong.
                    context.ProblemTexts.Add(new ProblemText
                    {
                        Id = Guid.NewGuid(),
                        ProblemId = problem.Id,
                        DocumentType = documentType,
                        Language = language,
                        MarkdownText = $"{documentType} {number} in {language}",
                        IsOriginal = language == Language.SK,
                        DateModified = DateTime.UtcNow,
                    });
                }
            }
        }
    }
}

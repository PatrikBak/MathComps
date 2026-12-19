using System.Collections.Immutable;
using MathComps.Domain.Contracts.Helpers;
using MathComps.Domain.Contracts.ProblemQuery;
using MathComps.Domain.Contracts.SearchBar;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Problems;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Problems;

/// <summary>
/// Integration tests for what the archive leaves out: that a round stamped to open later, a round the site hosted
/// even once it has opened, and a round of the proposals whatever its stamp says, are absent from everything the
/// archive serves, and that any other round whose instant has passed is served like the rest. A tag a person took off
/// a problem is left out the same way, and so is the solution of a round still holding its solutions back.
/// </summary>
/// <remarks>
/// A class of its own rather than more facts on <see cref="ProblemFilterServicePostgresTests"/>, whose seed is
/// pinned by exact counts across dozens of assertions that an extra round would all move. The seed here is built
/// so each hidden problem's tag, author and number are its alone: a facet that leaked would have to show them.
/// </remarks>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class ProblemVisibilityPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IProblemFilterService>(fixture)
{
    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services) =>
        // Register the problem services module the test resolves from
        services.AddProblemServices();

    /// <summary>
    /// Slug of the problem whose round carries no opening stamp.
    /// </summary>
    private const string OpenSlug = "75-csmo-a-i-1";

    /// <summary>
    /// Slug of the problem whose round was stamped to open in the past.
    /// </summary>
    private const string OpenedSlug = "75-csmo-a-iii-2";

    /// <summary>
    /// Slug of the problem whose round is stamped to open long after any test run.
    /// </summary>
    private const string EmbargoedSlug = "75-csmo-a-ii-3";

    /// <summary>
    /// Slug of the problem whose round the site hosted, and which has already opened.
    /// </summary>
    private const string HostedSlug = "75-mathcomps-elementary-september-4";

    /// <summary>
    /// Slug of the problem parked among the proposals, whose round carries no stamp.
    /// </summary>
    private const string ProposedSlug = "75-mathcomps-proposals-5";

    /// <summary>
    /// Slug of the tag a person took off the open problem, which no other problem carries.
    /// </summary>
    private const string RemovedTagSlug = "inequality";

    /// <summary>
    /// The solution of the open problem, whose round's solutions date has passed. Its last word is in no other text.
    /// </summary>
    private const string ShownSolution = "Využijeme paritu";

    /// <summary>
    /// The solution of the opened problem, whose round holds its solutions back past any test run. Its last word is
    /// in no other text.
    /// </summary>
    private const string HeldSolution = "Porovnáme obsahy";

    /// <summary>
    /// Verifies that the page holds the unstamped and the opened round's problems, and none of the embargoed, the
    /// hosted or the proposals round's.
    /// </summary>
    [Fact]
    public Task A_hidden_rounds_problems_are_absent_from_the_page() => RunTestAsync(async service =>
    {
        // Ask the library for everything it holds
        var (result, _) = await service.FilterAsync(EverythingQuery());

        // Only the unstamped and the opened round answer
        Assert.Equal([OpenSlug, OpenedSlug], result.Problems.Items.Select(problem => problem.Slug).Order());

        // And the total agrees, so the hidden ones are filtered rather than merely paged out
        Assert.Equal(2, result.Problems.TotalCount);
    });

    /// <summary>
    /// Verifies that a text search cannot find a proposal by its statement. The search reads the texts on a path of
    /// its own, so only the archive's rule applied after it keeps one out.
    /// </summary>
    [Fact]
    public Task A_text_search_does_not_find_a_proposal() => RunTestAsync(async service =>
    {
        // Search for a word only the proposal's statement holds
        var (result, _) = await service.FilterAsync(EverythingQuery("kladné"));

        // Nothing answers
        Assert.Equal(0, result.Problems.TotalCount);
    });

    /// <summary>
    /// Verifies that no facet counts a hidden round's problems. Each of them is the only holder of its tag, author
    /// and number, so a facet that reached past the gate would have to advertise one.
    /// </summary>
    [Fact]
    public Task No_facet_counts_a_hidden_rounds_problems() => RunTestAsync(async service =>
    {
        // Ask the library for everything it holds, which is the request that builds the base options
        var (result, _) = await service.FilterAsync(EverythingQuery());

        // The base options are built on a first-page request that asks for them
        Assert.NotNull(result.BaseOptions);

        // What the archive offers the whole library to be filtered by
        var options = result.BaseOptions;

        // The embargoed problem's tag is its alone, so the tag facet must not know it
        Assert.DoesNotContain(options.Tags, tag => tag.Slug == "number-theory");

        // Nor its author
        Assert.DoesNotContain(options.Authors, author => author.Slug == "carol-hidden");

        // Nor its number
        Assert.DoesNotContain(options.ProblemNumbers, number => number.Slug == "3");

        // Its competition holds nothing else either, so the tree must not carry that node
        Assert.DoesNotContain(CompetitionPaths(options.Competitions), path => path == "csmo-a-ii");

        // The hosted problem's tag is its alone too
        Assert.DoesNotContain(options.Tags, tag => tag.Slug == "combinatorics");

        // Nor its author
        Assert.DoesNotContain(options.Authors, author => author.Slug == "dave-hosted");

        // Nor its number
        Assert.DoesNotContain(options.ProblemNumbers, number => number.Slug == "4");

        // The proposal's tag is its alone as well
        Assert.DoesNotContain(options.Tags, tag => tag.Slug == "graph-theory");

        // Nor its author
        Assert.DoesNotContain(options.Authors, author => author.Slug == "erin-proposed");

        // Nor its number
        Assert.DoesNotContain(options.ProblemNumbers, number => number.Slug == "5");

        // And no node of the site's own branch, which the hosted problem and the proposal hang under, reaches the
        // tree, the root included
        Assert.DoesNotContain(
            CompetitionPaths(options.Competitions), path => TaxonomySlugs.IsAtOrUnder(path, "mathcomps"));

        // The season is shared with the rounds the archive serves, so it stays
        var season = Assert.Single(options.Seasons);

        // Counting only the problems that can be reached through it
        Assert.Equal(2, season.Count);
    });

    /// <summary>
    /// Verifies that the competition browser, which reads the problems on its own rather than through the filter,
    /// leaves the hidden rounds out too.
    /// </summary>
    [Fact]
    public Task The_competition_browser_leaves_a_hidden_round_out() => RunTestAsync(async service =>
    {
        // The browser's own view of the library
        var result = await service.GetCompetitionsBySeasonAsync(Language.SK);

        // The one season the seed holds
        var season = Assert.Single(result.Seasons);

        // Only the unstamped and the opened round's competitions are offered
        Assert.Equal(
            ["csmo-a-i", "csmo-a-iii"],
            season.Competitions.Select(competition => competition.Path).Order());

        // And they carry one problem each, so the hidden ones are counted nowhere
        Assert.All(season.Competitions, competition => Assert.Equal(1, competition.ProblemCount));
    });

    /// <summary>
    /// Verifies that a similar-problem edge cannot carry a hidden neighbour out beside a visible problem. This is
    /// the one place the gate reaches the edges between problems rather than the problems themselves.
    /// </summary>
    [Fact]
    public Task A_similar_problem_edge_does_not_surface_a_hidden_neighbour() => RunTestAsync(async service =>
    {
        // Ask the library for everything it holds
        var (result, _) = await service.FilterAsync(EverythingQuery());

        // The problem every edge hangs off
        var open = result.Problems.Items.Single(problem => problem.Slug == OpenSlug);

        // Its visible neighbour comes through, and the hidden ones are dropped along with their statements
        Assert.Equal([OpenedSlug], open.SimilarProblems.Select(similar => similar.Slug));
    });

    /// <summary>
    /// Verifies that a tag a person took off a problem is gone from everything the archive serves: the problem's own
    /// tags, the tag facet, and a filter by that tag, whichever way the filter combines its tags.
    /// </summary>
    /// <param name="tagLogic">How the filter combines the tags it is given.</param>
    [Theory]
    [InlineData(LogicToggle.Or)]
    [InlineData(LogicToggle.And)]
    public Task A_removed_tag_is_absent_from_the_archive(LogicToggle tagLogic) => RunTestAsync(async service =>
    {
        // Ask the library for everything it holds
        var (everything, _) = await service.FilterAsync(EverythingQuery());

        // The problem the tag was taken off
        var open = everything.Problems.Items.Single(problem => problem.Slug == OpenSlug);

        // It keeps only the tag still on it
        Assert.Equal(["algebra"], open.Tags.Select(tag => tag.Slug));

        // The base options are built on a first-page request that asks for them
        Assert.NotNull(everything.BaseOptions);

        // The removed tag is the open problem's alone, so the tag facet must not know it
        Assert.DoesNotContain(everything.BaseOptions.Tags, tag => tag.Slug == RemovedTagSlug);

        // Filter the library by the removed tag
        var (filtered, _) = await service.FilterAsync(EverythingQuery(tagSlugs: [RemovedTagSlug], tagLogic: tagLogic));

        // Nothing answers
        Assert.Equal(0, filtered.Problems.TotalCount);
    });

    /// <summary>
    /// Verifies that a round still holding its solutions back has its problem served with no solution, while a round
    /// whose solutions date has passed shows its own. The read by slug runs through the same filter, so it serves
    /// the problem the same way.
    /// </summary>
    [Fact]
    public Task A_held_solution_is_absent_from_its_served_problem() => RunTestAsync(async service =>
    {
        // Ask the library for everything it holds
        var (result, _) = await service.FilterAsync(EverythingQuery());

        // The solution of each served problem, by its slug
        var solutionBySlug = result.Problems.Items
            .ToDictionary(problem => problem.Slug, problem => problem.SolutionMarkdown);

        // The passed date shows its solution
        Assert.Equal(ShownSolution, solutionBySlug[OpenSlug]);

        // And the held one serves its problem with none
        Assert.Null(solutionBySlug[OpenedSlug]);
    });

    /// <summary>
    /// Verifies that a search reaching into the solutions cannot find a problem by a solution its round still holds
    /// back, while one whose date has passed is found by its own.
    /// </summary>
    [Fact]
    public Task A_search_in_solutions_does_not_find_a_held_solution() => RunTestAsync(async service =>
    {
        // Search the solutions for the shown solution's last word
        var (shown, _) = await service.FilterAsync(EverythingQuery("paritu", searchInSolution: true));

        // Its problem answers, so the search does reach the solutions
        Assert.Equal([OpenSlug], shown.Problems.Items.Select(problem => problem.Slug));

        // Search the solutions for the held solution's last word
        var (held, _) = await service.FilterAsync(EverythingQuery("obsahy", searchInSolution: true));

        // Nothing answers
        Assert.Equal(0, held.Problems.TotalCount);
    });

    /// <summary>
    /// Flattens a competition facet tree into the paths it names, at every depth.
    /// </summary>
    /// <param name="competitions">The roots of the tree.</param>
    /// <returns>Every path the tree carries.</returns>
    private static IEnumerable<string> CompetitionPaths(IEnumerable<CompetitionNodeOption> competitions) =>
        competitions.SelectMany(competition => CompetitionPaths(competition.Children).Prepend(competition.Path));

    /// <summary>
    /// A query that asks the library for everything it holds, narrowed to a search text and to tags where they are
    /// given.
    /// </summary>
    /// <param name="searchText">The text the problems are searched for, empty to run no search.</param>
    /// <param name="searchInSolution">Whether the search reaches into the solutions too.</param>
    /// <param name="tagSlugs">The tags the problems must carry, or null to filter by none.</param>
    /// <param name="tagLogic">How the filter combines the tags it is given.</param>
    /// <returns>The query.</returns>
    private static ProblemFilterOptions EverythingQuery(
        string searchText = "",
        bool searchInSolution = false,
        ImmutableList<string>? tagSlugs = null,
        LogicToggle tagLogic = LogicToggle.Or) => new(
        new FilterQuery(
            new FilterParameters(
                SearchText: searchText,
                SearchInSolution: searchInSolution,
                OlympiadYears: [],
                CompetitionPaths: [],
                ProblemNumbers: [],
                TagSlugs: tagSlugs ?? [],
                TagLogic: tagLogic,
                AuthorSlugs: [],
                AuthorLogic: LogicToggle.Or),
            PageSize: 10,
            PageNumber: 1,
            FavoritesOnly: false,
            IncludeBaseOptions: true),
        UserId: null,
        Language: Language.SK);

    /// <inheritdoc />
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The one season every round sat in, so the season facet can show what it still counts.
        var season = new Season
        {
            Id = Guid.NewGuid(),
            StartYear = 2025,
            EditionNumber = 75
        };
        context.Seasons.Add(season);

        // The competition the archive's own rounds hang under, placed as a root so its children sort beneath it.
        CompetitionTreeSeed.Root(context, "csmo", 100);

        // A round carrying no opening stamp, which is how most rounds open and the one the archive must keep
        // serving.
        var openRound = Round(context, season, "csmo-a-i", new DateOnly(2025, 9, 1), visibleSince: null);

        // Its solutions were held back until yesterday, so they show by now.
        openRound.SolutionsVisibleSince = DateTimeOffset.UtcNow.AddDays(-1);

        // A round stamped to open long after any test run, which is the embargo itself.
        var embargoedRound = Round(
            context, season, "csmo-a-ii", new DateOnly(2025, 9, 2), DateTimeOffset.UtcNow.AddYears(1));

        // A round whose stamp has already passed, which the archive must treat as open.
        var openedRound = Round(
            context, season, "csmo-a-iii", new DateOnly(2025, 9, 3), DateTimeOffset.UtcNow.AddDays(-1));

        // Its solutions are held back long after any test run, while its problems are already served.
        openedRound.SolutionsVisibleSince = DateTimeOffset.UtcNow.AddYears(1);

        // A group of competitions the site ran, closed yesterday, so its own embargo has lifted.
        var hostedGroup = new HostedGroup
        {
            Id = Guid.CreateVersion7(),
            Slug = "mc-2025-1",
            OpensAt = DateTimeOffset.UtcNow.AddDays(-15),
            ClosesAt = DateTimeOffset.UtcNow.AddDays(-1),
            ClockMinutes = 120,
            AllowsReentry = false,
            ProblemCount = 1,
        };
        context.HostedGroups.Add(hostedGroup);

        // Its round, open since the close, which only the hosting can keep out of the archive.
        var hostedRound = Round(
            context, season, "mathcomps-elementary-september", new DateOnly(2025, 9, 14), hostedGroup.ClosesAt);

        // The round runs in that group.
        hostedRound.HostedGroupId = hostedGroup.Id;

        // A round of the proposals carrying no stamp, as one would after an import that dropped it, so only its
        // place in the taxonomy can keep it out.
        var proposalsRound = Round(
            context, season, "mathcomps-proposals", new DateOnly(2025, 9, 15), visibleSince: null);

        // One author per problem, so an author surfacing at all names which problem leaked.
        var alice = Author(context, "Alice Open", "alice-open");
        var bob = Author(context, "Bob Opened", "bob-opened");
        var carol = Author(context, "Carol Hidden", "carol-hidden");
        var dave = Author(context, "Dave Hosted", "dave-hosted");
        var erin = Author(context, "Erin Proposed", "erin-proposed");

        // One stored tag per problem, so a tag surfacing at all names which problem leaked.
        var algebra = await context.Tags.SingleAsync(tag => tag.Slug == "algebra");
        var geometry = await context.Tags.SingleAsync(tag => tag.Slug == "geometry");
        var numberTheory = await context.Tags.SingleAsync(tag => tag.Slug == "number-theory");
        var combinatorics = await context.Tags.SingleAsync(tag => tag.Slug == "combinatorics");
        var graphTheory = await context.Tags.SingleAsync(tag => tag.Slug == "graph-theory");

        // The problem in the unstamped round.
        var open = Problem(
            context, OpenSlug, openRound, number: 1, alice, algebra, "Nech je dané prvočíslo.", ShownSolution);

        // The person who takes a tag off it.
        var remover = new User { Id = Guid.CreateVersion7(), ExternalId = "ext-remover" };
        context.Users.Add(remover);

        // The stored tag the person takes off it.
        var removedTag = await context.Tags.SingleAsync(tag => tag.Slug == RemovedTagSlug);

        // That tag on the problem, taken off. No other problem carries it, so the tag showing up anywhere means the
        // removal leaked.
        open.ProblemTagsAll.Add(new ProblemTag
        {
            ProblemId = open.Id,
            TagId = removedTag.Id,
            TagType = removedTag.TagType,
            RemovedAt = DateTimeOffset.UtcNow.AddDays(-1),
            RemovedByUserId = remover.Id
        });

        // The problem in the round that has already opened.
        var opened = Problem(
            context, OpenedSlug, openedRound, number: 2, bob, geometry, "Nech je daný trojuholník.", HeldSolution);

        // The problem nobody may read yet.
        var embargoed = Problem(
            context, EmbargoedSlug, embargoedRound, number: 3, carol, numberTheory, "Nech je dané celé číslo.");

        // The problem in the round the site hosted.
        var hosted = Problem(
            context, HostedSlug, hostedRound, number: 4, dave, combinatorics, "Nech je daná tabuľka.");

        // The problem parked among the proposals.
        var proposed = Problem(
            context, ProposedSlug, proposalsRound, number: 5, erin, graphTheory, "Nech sú dané kladné čísla.");

        // Every edge hangs off the visible problem and scores well past the threshold, so only the gate can drop one.
        open.SimilarProblems.Add(new ProblemSimilarity
        {
            SourceProblemId = open.Id,
            SimilarProblemId = opened.Id,
            SimilarityScore = 0.95
        });
        open.SimilarProblems.Add(new ProblemSimilarity
        {
            SourceProblemId = open.Id,
            SimilarProblemId = embargoed.Id,
            SimilarityScore = 0.99
        });
        open.SimilarProblems.Add(new ProblemSimilarity
        {
            SourceProblemId = open.Id,
            SimilarProblemId = hosted.Id,
            SimilarityScore = 0.97
        });
        open.SimilarProblems.Add(new ProblemSimilarity
        {
            SourceProblemId = open.Id,
            SimilarProblemId = proposed.Id,
            SimilarityScore = 0.98
        });

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Tracks one round of a competition in a season, raising the competition chain its path names.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="season">The season the round sat in.</param>
    /// <param name="competitionPath">The path of the competition the round is a sitting of.</param>
    /// <param name="date"><inheritdoc cref="Round.Date" path="/summary"/></param>
    /// <param name="visibleSince"><inheritdoc cref="Round.VisibleSince" path="/summary"/></param>
    /// <returns>The tracked round.</returns>
    private static Round Round(
        MathCompsDbContext context,
        Season season,
        string competitionPath,
        DateOnly date,
        DateTimeOffset? visibleSince)
    {
        // The round under the deepest competition its path names.
        var round = new Round
        {
            Id = Guid.NewGuid(),
            CompetitionId = CompetitionTreeSeed.Chain(context, competitionPath).Id,
            SeasonId = season.Id,
            Date = date,
            VisibleSince = visibleSince
        };
        context.Rounds.Add(round);

        // The tracked round
        return round;
    }

    /// <summary>
    /// Tracks one author.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="name">The author's display name.</param>
    /// <param name="slug">The author's slug.</param>
    /// <returns>The tracked author.</returns>
    private static Author Author(MathCompsDbContext context, string name, string slug)
    {
        // The author row
        var author = new Author { Id = Guid.NewGuid(), Name = name, Slug = slug };
        context.Authors.Add(author);

        // The tracked author
        return author;
    }

    /// <summary>
    /// Tracks one problem with a Slovak statement, a single author and a single tag, and a Slovak solution where one
    /// is given.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="slug">The problem's slug.</param>
    /// <param name="round">The round the problem belongs to.</param>
    /// <param name="number">The problem's number within its competition.</param>
    /// <param name="author">The problem's sole author.</param>
    /// <param name="tag">The problem's sole tag.</param>
    /// <param name="statement">The statement text, in Slovak.</param>
    /// <param name="solution">The solution text, in Slovak, or null for a problem with none.</param>
    /// <returns>The tracked problem.</returns>
    private static Problem Problem(
        MathCompsDbContext context,
        string slug,
        Round round,
        int number,
        Author author,
        Tag tag,
        string statement,
        string? solution = null)
    {
        // The problem row
        var problem = new Problem
        {
            Id = Guid.NewGuid(),
            Slug = slug,
            RoundId = round.Id,
            Number = number
        };

        // Its statement, which is also what a text search would match on
        problem.Texts.Add(new ProblemText
        {
            Id = Guid.NewGuid(),
            ProblemId = problem.Id,
            DocumentType = DocumentType.Statement,
            RawText = statement,
            MarkdownText = statement,
            Language = Language.SK,
            DateModified = DateTime.UtcNow,
            IsOriginal = true
        });

        // Its solution, where it has one
        if (solution is not null)
            problem.Texts.Add(new ProblemText
            {
                Id = Guid.NewGuid(),
                ProblemId = problem.Id,
                DocumentType = DocumentType.Solution,
                RawText = solution,
                MarkdownText = solution,
                Language = Language.SK,
                DateModified = DateTime.UtcNow,
                IsOriginal = true
            });

        // Its author
        problem.ProblemAuthors.Add(new ProblemAuthor
        {
            ProblemId = problem.Id,
            AuthorId = author.Id,
            Ordinal = 1
        });

        // Its tag, still on it, so it reaches the facet
        problem.ProblemTagsAll.Add(ProblemTag.Imported(problem.Id, tag, DateTimeOffset.UtcNow));

        // Track it
        context.Problems.Add(problem);

        // The tracked problem
        return problem;
    }
}

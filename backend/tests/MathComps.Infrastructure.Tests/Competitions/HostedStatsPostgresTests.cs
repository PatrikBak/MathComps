using MathComps.Domain.Contracts.Competitions;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;

namespace MathComps.Infrastructure.Tests.Competitions;

/// <summary>
/// Integration tests for what the finished hosted groups left behind as <see cref="IHostedStatsService"/> reads it
/// against a real PostgreSQL database: how many students talked problems through and how many problems, school year
/// by school year, which groups are still being marked, and that all of it agrees with the competitions' own results.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class HostedStatsPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IHostedStatsService>(fixture)
{
    /// <summary>
    /// What addresses the round of the group that ran in the spring of the 2025 school year.
    /// </summary>
    private const string SpringSlug = "advanced-september-2025";

    /// <summary>
    /// What addresses the round of the group that ran in September 2026, still waiting on a mark.
    /// </summary>
    private const string SeptemberSlug = "advanced-september-2026";

    /// <summary>
    /// What addresses the round of the group that ran in October 2026, marked in full.
    /// </summary>
    private const string OctoberSlug = "advanced-october-2026";

    /// <summary>
    /// When the spring group's students started their clocks.
    /// </summary>
    private static readonly DateTimeOffset _springStartedAt = new(2026, 5, 10, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When the September group's students started their clocks.
    /// </summary>
    private static readonly DateTimeOffset _septemberStartedAt = new(2026, 9, 10, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When the October group's students started their clocks.
    /// </summary>
    private static readonly DateTimeOffset _octoberStartedAt = new(2026, 10, 10, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The grader every grade is written by.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The registry the slugs resolve through
        services.AddLocalization();

        // The terms the competitions service runs on, none of which the results read
        services.Configure<HostedCompetitionOptions>(options => options.MaxNoteChars = 1000);

        // The window after an entry in which its student may still comment, which the results never read
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // Who prepares competitions
        services.AddOrganizationMembers();

        // The service under test
        services.AddScoped<IHostedStatsService, HostedStatsService>();

        // The competitions' own results, which the counts have to agree with
        services.AddScoped<IHostedCompetitionService, HostedCompetitionService>();
    }

    /// <summary>
    /// Students and the problems they talked through are counted per school year, in every finished group of it. Ada
    /// sat two groups of 2026 and counts once there, and again in 2025. Left out: a student who sat and said nothing,
    /// one who wrote only after their clock ran out, one who gave the entry up, one already preparing the
    /// competitions when the clock started, and anybody in a group still taking entries or in the practice one. A
    /// deleted account counts, as its row stands in the results.
    /// </summary>
    [Fact]
    public Task Students_and_solutions_are_counted_once_per_school_year() => RunTestAsync(async service =>
    {
        // The stats
        var stats = await service.GetStatsAsync();

        // 2026: Ada, Bob, Cyril and the deleted account, over seven problems; 2025: Ada and Bea over three
        Assert.Equal(
            [new SchoolYearStatsDto(2026, 4, 7), new SchoolYearStatsDto(2025, 2, 3)],
            stats.SchoolYears);
    });

    /// <summary>
    /// A finished group is being marked while a problem a student wrote about waits on its final mark. Bob's does in
    /// September, while October and the spring are marked in full.
    /// </summary>
    [Fact]
    public Task A_group_with_a_problem_waiting_on_its_final_mark_is_being_marked() => RunTestAsync(async service =>
    {
        // The stats
        var stats = await service.GetStatsAsync();

        // Only September
        Assert.Equal(["mc-september"], stats.GroupsBeingMarked);
    });

    /// <summary>
    /// The counts are what the competitions' own results show. Read for every finished round through
    /// <see cref="IHostedCompetitionService.GetResultsAsync"/>, as a reader who sat none of them reads it, the rows
    /// give the same students and problems per school year and the same groups still waiting on a mark.
    /// </summary>
    [Fact]
    public Task The_counts_agree_with_the_results_of_every_finished_round() => RunTestAsync(async service =>
    {
        // The stats
        var stats = await service.GetStatsAsync();

        // Every finished round with its group and school year, the newest group first
        var rounds = new[]
        {
            (StartYear: 2026, GroupSlug: "mc-october", RoundSlug: OctoberSlug),
            (StartYear: 2026, GroupSlug: "mc-september", RoundSlug: SeptemberSlug),
            (StartYear: 2025, GroupSlug: "mc-spring", RoundSlug: SpringSlug),
        };

        // Each round's results as anybody not sitting it reads them
        var results = await QueryValueAsync<IHostedCompetitionService, Dictionary<string, CompetitionResultsDto>>(
            async (_, competitions) =>
            {
                // The results by round
                var read = new Dictionary<string, CompetitionResultsDto>();

                // One read per round
                foreach (var (_, _, roundSlug) in rounds)
                    read[roundSlug] = await competitions.GetResultsAsync(null, roundSlug);

                // Every round's results
                return read;
            });

        // What the rows of each school year add up to, a student told apart by their name
        var expectedYears = rounds
            .GroupBy(round => round.StartYear)
            .Select(year =>
            {
                // Every row of the year's rounds
                var rows = year.SelectMany(round => results[round.RoundSlug].Rows).ToList();

                // The students, and the cells with a conversation behind them
                return new SchoolYearStatsDto(
                    year.Key,
                    rows.Select(row => row.Student.Username).Distinct().Count(),
                    rows.Sum(row => row.Cells.Count(cell => cell is ScoredCellDto or PendingCellDto)));
            })
            .ToList();

        // The groups with a cell waiting on its mark
        var expectedMarking = rounds
            .Where(round => results[round.RoundSlug].Rows.Any(row => row.Cells.Any(cell => cell is PendingCellDto)))
            .Select(round => round.GroupSlug)
            .ToList();

        // The same counts
        Assert.Equal(expectedYears, stats.SchoolYears);
        Assert.Equal(expectedMarking, stats.GroupsBeingMarked);
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The two school years' seasons
        var season2025 = new Season { Id = Guid.NewGuid(), StartYear = 2025, EditionNumber = 75 };
        var season2026 = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.AddRange(season2025, season2026);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // The grader
        context.Users.Add(NewUser(_graderId, "Grader"));

        // The spring group of 2025, closed
        var springGroup = NewGroup(
            context, "mc-spring", new DateTimeOffset(2026, 5, 4, 8, 0, 0, TimeSpan.Zero), _springStartedAt.AddDays(8));
        var (springFirst, springSecond) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var springRound = Guid.CreateVersion7();
        NewRound(
            context, season2025, springGroup, springRound, "mathcomps-advanced-september", springFirst, springSecond);

        // The September group of 2026, closed
        var septemberGroup = NewGroup(
            context,
            "mc-september",
            new DateTimeOffset(2026, 9, 7, 8, 0, 0, TimeSpan.Zero),
            _septemberStartedAt.AddDays(11));
        var (septemberFirst, septemberSecond) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var septemberRound = Guid.CreateVersion7();
        NewRound(
            context, season2026, septemberGroup, septemberRound, "mathcomps-advanced-september",
            septemberFirst, septemberSecond);

        // The October group of 2026, closed
        var octoberGroup = NewGroup(
            context,
            "mc-october",
            new DateTimeOffset(2026, 10, 5, 8, 0, 0, TimeSpan.Zero),
            _octoberStartedAt.AddDays(9));
        var (octoberFirst, octoberSecond) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var octoberRound = Guid.CreateVersion7();
        NewRound(
            context, season2026, octoberGroup, octoberRound, "mathcomps-advanced-october", octoberFirst, octoberSecond);

        // A group still taking entries, and the practice one, which nobody grades
        var openStartedAt = DateTimeOffset.UtcNow.AddHours(-2);
        var openGroup = NewGroup(context, "mc-open", openStartedAt.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var (openFirst, openSecond) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var openRound = Guid.CreateVersion7();
        NewRound(context, season2026, openGroup, openRound, "mathcomps-advanced-november", openFirst, openSecond);
        var practiceGroup = NewGroup(
            context, "mc-practice", new DateTimeOffset(2026, 8, 1, 8, 0, 0, TimeSpan.Zero), closesAt: null);
        var (practiceFirst, practiceSecond) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var practiceRound = Guid.CreateVersion7();
        NewRound(
            context, season2026, practiceGroup, practiceRound, "mathcomps-practice", practiceFirst, practiceSecond);

        // Ada: both problems in September, one in October and one in the spring, every grade final
        var ada = Student(context, "Ada");
        var adaSeptember = Sit(context, ada, septemberRound, _septemberStartedAt);
        Talk(context, adaSeptember, septemberFirst, mark: 6);
        Talk(context, adaSeptember, septemberSecond, mark: 4);
        Talk(context, Sit(context, ada, octoberRound, _octoberStartedAt), octoberFirst, mark: 5);
        Talk(context, Sit(context, ada, springRound, _springStartedAt), springFirst, mark: 7);

        // Bea: both problems of the spring, marked
        var bea = Student(context, "Bea");
        var beaSpring = Sit(context, bea, springRound, _springStartedAt);
        Talk(context, beaSpring, springFirst, mark: 3);
        Talk(context, beaSpring, springSecond, mark: 2);

        // Bob: one problem in September, no grade yet
        Talk(context, Sit(context, Student(context, "Bob"), septemberRound, _septemberStartedAt), septemberFirst);

        // Cyril: both problems in October, marked
        var cyrilOctober = Sit(context, Student(context, "Cyril"), octoberRound, _octoberStartedAt);
        Talk(context, cyrilOctober, octoberFirst, mark: 1);
        Talk(context, cyrilOctober, octoberSecond, mark: 0);

        // A deleted account: one problem in October, marked
        var gone = Student(context, "Gone", isDeleted: true);
        Talk(context, Sit(context, gone, octoberRound, _octoberStartedAt), octoberFirst, mark: 4);

        // Dana: sat September and said nothing
        Sit(context, Student(context, "Dana"), septemberRound, _septemberStartedAt);

        // Eva: wrote about September only once her clock had run out, and was graded on it anyway
        Talk(
            context,
            Sit(context, Student(context, "Eva"), septemberRound, _septemberStartedAt),
            septemberFirst,
            minutes: 200,
            mark: 6);

        // Filip: gave September up
        var filip = Student(context, "Filip");
        context.HostedEntries.Add(new HostedEntry
        {
            UserId = filip,
            RoundId = septemberRound,
            ForfeitedAt = _septemberStartedAt,
        });

        // Filip's conversation about the first problem of September, ten minutes after the entry was given up
        NewConversation(context, Guid.CreateVersion7(), filip, septemberFirst, _septemberStartedAt.AddMinutes(10));

        // Gita: preparing the competitions the day before her September clock started, so nobody grades her
        var gita = Student(context, "Gita");
        SelectionSeed.NewMember(context, "gita@example.com", _septemberStartedAt.AddDays(-1));
        Talk(context, Sit(context, gita, septemberRound, _septemberStartedAt), septemberFirst, mark: 7);

        // Ivo: wrote in the group still taking entries and in the practice one
        var ivo = Student(context, "Ivo");
        Talk(context, Sit(context, ivo, openRound, openStartedAt), openFirst, mark: 7);
        Talk(context, Sit(context, ivo, practiceRound, openStartedAt), practiceFirst);

        // Save seeded data
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Tracks a student's account.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="username">The student's username, which also names their address.</param>
    /// <param name="isDeleted"><inheritdoc cref="User.IsDeleted" path="/summary"/></param>
    /// <returns>The student's id.</returns>
    private static Guid Student(MathCompsDbContext context, string username, bool isDeleted = false)
    {
        // The account
        var userId = Guid.CreateVersion7();
        var student = NewUser(userId, username);
        student.IsDeleted = isDeleted;
        context.Users.Add(student);

        // Whoever holds it
        return userId;
    }

    /// <summary>
    /// Tracks a student's entry into a round, its clock started.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="userId">The student.</param>
    /// <param name="roundId">The round.</param>
    /// <param name="startedAt"><inheritdoc cref="HostedEntry.StartedAt" path="/summary"/></param>
    /// <returns>The entry.</returns>
    private static HostedEntry Sit(MathCompsDbContext context, Guid userId, Guid roundId, DateTimeOffset startedAt)
    {
        // The entry
        var entry = NewEntry(userId, roundId, startedAt);
        context.HostedEntries.Add(entry);

        // The tracked entry
        return entry;
    }

    /// <summary>
    /// Tracks a student's conversation about one problem of their entry, and the final grade on it where one is
    /// given.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="entry">The student's entry, whose clock the minutes count on.</param>
    /// <param name="problemId">The problem.</param>
    /// <param name="minutes">How far into the clock the conversation opened.</param>
    /// <param name="mark">The final mark; null while nobody has graded it.</param>
    private void Talk(
        MathCompsDbContext context, HostedEntry entry, Guid problemId, int minutes = 10, int? mark = null)
    {
        // The conversation
        NewConversation(
            context, Guid.CreateVersion7(), entry.UserId, problemId, entry.StartedAt!.Value.AddMinutes(minutes));

        // The grade, where there is one
        if (mark is { } given)
            context.HostedGrades.Add(
                NewGrade(entry.Id, problemId, _graderId, given, help: 0, isFinal: true, DateTimeOffset.UtcNow));
    }
}

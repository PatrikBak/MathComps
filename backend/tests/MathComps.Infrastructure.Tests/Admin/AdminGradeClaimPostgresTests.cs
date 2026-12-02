using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using static MathComps.Infrastructure.Tests.TestInfrastructure.GradingBoards;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.Admin;

/// <summary>
/// Integration tests for the claims <see cref="AdminGradingService"/> lets graders put on grades, against a real
/// PostgreSQL database: who the board says holds one, who may take or let go of it, what ends it, and how two graders
/// reaching for one grade at once leave it with one holder.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class AdminGradeClaimPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IAdminGradingService>(fixture)
{
    /// <summary>
    /// What addresses the graded group.
    /// </summary>
    private const string GradedSlug = "mc-graded";

    /// <summary>
    /// When every seeded clock started, days before the group closed, so every student's notes have long closed.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The grader claiming most grades.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// A second grader, reaching for the same grades.
    /// </summary>
    private readonly Guid _otherGraderId = Guid.CreateVersion7();

    /// <summary>
    /// A student who spoke about both problems.
    /// </summary>
    private readonly Guid _aliceId = Guid.CreateVersion7();

    /// <summary>
    /// A second student, who spoke about the first problem alone.
    /// </summary>
    private readonly Guid _bobId = Guid.CreateVersion7();

    /// <summary>
    /// The round's first problem, the one both students spoke about.
    /// </summary>
    private readonly Guid _firstId = Guid.CreateVersion7();

    /// <summary>
    /// The round's second problem, which Alice alone spoke about.
    /// </summary>
    private readonly Guid _secondId = Guid.CreateVersion7();

    /// <summary>
    /// Alice's entry into the round.
    /// </summary>
    private readonly Guid _aliceEntryId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The reader of when a student started preparing the competitions.
        services.AddOrganizationMembers();

        // The service under test.
        services.AddScoped<IAdminGradingService, AdminGradingService>();

        // The note window a grade waits out before it can go final.
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // No grace past an entry's end, every seeded entry having ended long ago.
        services.Configure<HostedNoteWindowOptions>(options => options.GraceMinutes = 0);

        // The test site, which a results mail links into.
        services.AddSiteSettings(new ConfigurationBuilder().AddInMemoryCollection(TestSite.Configuration).Build());

        // The writer of the mail a grade going final may send.
        services.AddScoped<IResultsMailWriter, ResultsMailWriter>();

        // The names a group is called by.
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();
    }

    /// <summary>
    /// A claim shows on the grade it was put on, naming its holder, and is the reader's own only when the reader
    /// holds it. Every other grade shows no claim.
    /// </summary>
    [Fact]
    public Task A_claim_shows_on_its_grade_and_is_own_to_its_holder_alone() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // The board as the grader reads it
        var graderBoard = await service.GetBoardAsync(_graderId, GradedSlug);

        // The claim, naming the grader as its own
        Assert.Equal((_graderId, true), ClaimOf(graderBoard, _aliceId, _firstId));

        // The board as the other grader reads it
        var otherBoard = await service.GetBoardAsync(_otherGraderId, GradedSlug);

        // The same claim, not theirs
        Assert.Equal((_graderId, false), ClaimOf(otherBoard, _aliceId, _firstId));

        // Nobody's claim on Bob's grade
        Assert.Null(Assert.IsType<OpenGradeCellDto>(GradeOf(otherBoard, _bobId, _firstId).Cell).Claim);
    });

    /// <summary>
    /// A claimed grade refuses every other grader and stays its holder's, while the holder claiming it again changes
    /// nothing.
    /// </summary>
    [Fact]
    public Task A_claimed_grade_refuses_other_graders_but_not_its_holder() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // The other grader reaching for it is refused
        await Assert.ThrowsAsync<HostedGradeClaimedException>(
            () => service.ClaimAsync(_otherGraderId, _firstId, _aliceId));

        // The grader claiming it again goes through
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // One claim, still the grader's
        Assert.Equal(Holding((_aliceId, _firstId, _graderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// Only the holder lets go of a claim: another grader letting go is refused and leaves it standing, the holder
    /// letting go frees the grade, and letting go of a grade nobody holds changes nothing.
    /// </summary>
    [Fact]
    public Task Only_the_holder_lets_go_of_a_claim() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // The other grader letting go of it is refused
        await Assert.ThrowsAsync<HostedGradeClaimedException>(
            () => service.ReleaseAsync(_otherGraderId, _firstId, _aliceId));

        // Still the grader's
        Assert.Equal(Holding((_aliceId, _firstId, _graderId)), await ReadHoldersAsync());

        // The grader lets go
        await service.ReleaseAsync(_graderId, _firstId, _aliceId);

        // Nobody holds it
        Assert.Empty(await ReadHoldersAsync());

        // The other grader letting go of the grade nobody holds goes through
        await service.ReleaseAsync(_otherGraderId, _firstId, _aliceId);

        // And the other grader can now claim it
        await service.ClaimAsync(_otherGraderId, _firstId, _aliceId);

        // Theirs
        Assert.Equal(Holding((_aliceId, _firstId, _otherGraderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// Nothing anybody changes in a grade ends the claim on it short of making it final: not the holder's mark,
    /// comment or help, nor another grader's mark.
    /// </summary>
    [Fact]
    public Task Changing_a_grade_keeps_the_claim_on_it() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // Gives it a mark
        await service.UpdateGradeAsync(
            _graderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(4)));

        // Writes a comment
        await service.UpdateGradeAsync(_graderId, _firstId, _aliceId, new UpdateGradeRequest(InternalComment: "Hm."));

        // And sets the help
        await service.UpdateGradeAsync(_graderId, _firstId, _aliceId, new UpdateGradeRequest(Help: 1));

        // The other grader corrects the mark
        await service.UpdateGradeAsync(
            _otherGraderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(3)));

        // Still the grader's
        Assert.Equal(Holding((_aliceId, _firstId, _graderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// A grader holds as many claims as they take, each one refusing the other graders, and lets go of each on its own.
    /// </summary>
    [Fact]
    public Task A_grader_holds_several_claims_at_once() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // Her second
        await service.ClaimAsync(_graderId, _secondId, _aliceId);

        // And Bob's first
        await service.ClaimAsync(_graderId, _firstId, _bobId);

        // The other grader reaching for Bob's is refused
        await Assert.ThrowsAsync<HostedGradeClaimedException>(
            () => service.ClaimAsync(_otherGraderId, _firstId, _bobId));

        // The grader lets go of Alice's first problem
        await service.ReleaseAsync(_graderId, _firstId, _aliceId);

        // The other two still the grader's
        Assert.Equal(
            Holding((_aliceId, _secondId, _graderId), (_bobId, _firstId, _graderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// A grade made final by one change ends the claim on it, whoever holds it, and no claim on another grade.
    /// </summary>
    [Fact]
    public Task A_grade_made_final_ends_the_claim_on_it_alone() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // And her second
        await service.ClaimAsync(_graderId, _secondId, _aliceId);

        // The other grader claims Bob's first
        await service.ClaimAsync(_otherGraderId, _firstId, _bobId);

        // The other grader marks Alice's first problem and makes it final with one change
        await service.UpdateGradeAsync(
            _otherGraderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(3), IsFinal: true));

        // The claims on the other grades still standing
        Assert.Equal(
            Holding((_aliceId, _secondId, _graderId), (_bobId, _firstId, _otherGraderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// Making a problem final ends the claim on each grade it settles, whoever holds it, and no claim on a grade it
    /// leaves open or on another problem.
    /// </summary>
    [Fact]
    public Task A_problem_made_final_ends_the_claims_on_the_grades_it_settles_alone() => RunTestAsync(async service =>
    {
        // The grader claims Alice's first problem
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // And her second
        await service.ClaimAsync(_graderId, _secondId, _aliceId);

        // The other grader claims Bob's first
        await service.ClaimAsync(_otherGraderId, _firstId, _bobId);

        // The other grader marks Alice's first problem
        await service.UpdateGradeAsync(
            _otherGraderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(3)));

        // The other grader makes the first problem final for both, which settles Alice's alone, Bob's having no mark
        await service.FinalizeGradesAsync(_otherGraderId, _firstId, [_aliceId, _bobId]);

        // The claims on the grades it left alone still standing
        Assert.Equal(
            Holding((_aliceId, _secondId, _graderId), (_bobId, _firstId, _otherGraderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// A grade marked but not yet final takes a claim, for a second pass over it.
    /// </summary>
    [Fact]
    public Task A_marked_grade_not_yet_final_takes_a_claim() => RunTestAsync(async service =>
    {
        // The other grader marks Alice's first problem
        await service.UpdateGradeAsync(
            _otherGraderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(4)));

        // The grader claims it
        await service.ClaimAsync(_graderId, _firstId, _aliceId);

        // The grader's
        Assert.Equal(Holding((_aliceId, _firstId, _graderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// A final grade takes no claim, and a grade nobody gives, one for a problem the student never spoke about, takes
    /// none either.
    /// </summary>
    [Fact]
    public Task A_final_grade_and_a_grade_nobody_gives_take_no_claim() => RunTestAsync(async service =>
    {
        // Alice's first problem marked and made final
        await service.UpdateGradeAsync(
            _otherGraderId, _firstId, _aliceId, new UpdateGradeRequest(new GradeMarkChange(3), IsFinal: true));

        // Claiming it is refused
        await Assert.ThrowsAsync<HostedGradeClaimFinalException>(
            () => service.ClaimAsync(_graderId, _firstId, _aliceId));

        // Claiming Bob's second problem, which he never spoke about, is refused
        await Assert.ThrowsAsync<HostedGradeTargetException>(
            () => service.ClaimAsync(_graderId, _secondId, _bobId));

        // Neither left a claim
        Assert.Empty(await ReadHoldersAsync());
    });

    /// <summary>
    /// Of two graders claiming one grade at once, one holds it and the other is refused. Two claims run side by side
    /// would mostly not overlap, so the other grader's is held open by hand, written but not landed, until this one
    /// is seen queued behind it.
    /// </summary>
    [Fact]
    public Task Of_two_graders_claiming_at_once_one_holds_it() => RunTestAsync(async service =>
    {
        // The other grader's claim, held open while the grader claims
        await QueryAsync(async context =>
        {
            // The other grader in the middle of a claim
            await using var transaction = await context.Database.BeginTransactionAsync();

            // The other grader's claim on Alice's first problem
            context.HostedGradeClaims.Add(
                new HostedGradeClaim { EntryId = _aliceEntryId, ProblemId = _firstId, GraderId = _otherGraderId });

            // Written inside that transaction
            await context.SaveChangesAsync();

            // The grader's claim meanwhile, left waiting on the other's
            var waiting = Record.ExceptionAsync(() => service.ClaimAsync(_graderId, _firstId, _aliceId));

            // Wait until it is queued behind the claim held open
            await WaitForLockWaiterAsync();

            // The other grader's claim lands
            await transaction.CommitAsync();

            // The grader's, once let through, refused
            Assert.IsType<HostedGradeClaimedException>(await waiting);
        });

        // The other grader holds it
        Assert.Equal(Holding((_aliceId, _firstId, _otherGraderId)), await ReadHoldersAsync());
    });

    /// <summary>
    /// A claim arriving while the grade is being made final waits for that change, and is then refused, since the
    /// grade it would land on is final. The change is held open by hand on Alice's entry until the claim is seen
    /// queued.
    /// </summary>
    [Fact]
    public Task A_claim_waiting_on_a_grade_going_final_is_refused() => RunTestAsync(async service =>
    {
        // Another grader's change, held open on Alice's entry while the grader claims
        await QueryAsync(async context =>
        {
            // Another grader in the middle of a change
            await using var transaction = await context.Database.BeginTransactionAsync();

            // The change holding Alice's entry
            await context.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM hosted_entries WHERE id = {_aliceEntryId} FOR UPDATE");

            // The grader's claim meanwhile, left waiting on the entry
            var waiting = Record.ExceptionAsync(() => service.ClaimAsync(_graderId, _firstId, _aliceId));

            // Wait until it is queued behind the held entry
            await WaitForLockWaiterAsync();

            // The other grader's final mark
            context.HostedGrades.Add(NewGrade(
                _aliceEntryId, _firstId, _otherGraderId, mark: 3, help: 0, isFinal: true,
                DateTimeOffset.UtcNow.TruncateToMicroseconds()));

            // Written inside the held change
            await context.SaveChangesAsync();

            // The change lands
            await transaction.CommitAsync();

            // The claim, once let through, refused
            Assert.IsType<HostedGradeClaimFinalException>(await waiting);
        });

        // Nobody holds the grade
        Assert.Empty(await ReadHoldersAsync());
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The graders and the students
        context.Users.AddRange(
            NewUser(_graderId, "Grader"),
            NewUser(_otherGraderId, "OtherGrader"),
            NewUser(_aliceId, "Alice"),
            NewUser(_bobId, "Bob"));

        // The one season the round sits in
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // The graded group, closed days after the clocks started
        var group = NewGroup(context, GradedSlug, _startedAt.AddDays(-5), _startedAt.AddDays(5));

        // The round's id
        var roundId = Guid.CreateVersion7();

        // Its one round, holding both problems
        NewRound(context, season, group, roundId, "mathcomps-advanced-september", _firstId, _secondId);

        // Alice's entry
        context.HostedEntries.Add(new HostedEntry
        {
            Id = _aliceEntryId,
            UserId = _aliceId,
            RoundId = roundId,
            StartedAt = _startedAt,
        });

        // Her conversation about the first problem inside it
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _firstId, _startedAt.AddMinutes(10));

        // And about the second
        NewConversation(context, Guid.CreateVersion7(), _aliceId, _secondId, _startedAt.AddMinutes(30));

        // Bob's entry
        context.HostedEntries.Add(NewEntry(_bobId, roundId, _startedAt));

        // His conversation about the first problem inside it
        NewConversation(context, Guid.CreateVersion7(), _bobId, _firstId, _startedAt.AddMinutes(20));

        // Submit changes
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Reads who holds the claim on one grade, and whether the board's reader is that holder.
    /// </summary>
    /// <param name="board">The board to read.</param>
    /// <param name="userId">The entrant.</param>
    /// <param name="problemId">The problem.</param>
    /// <returns>The holder and whether the claim is the reader's own.</returns>
    private static (Guid? HolderId, bool? IsOwn) ClaimOf(GradingBoardDto board, Guid userId, Guid problemId)
    {
        // The claim on the grade, which only an open grade takes, if any
        var claim = Assert.IsType<OpenGradeCellDto>(GradeOf(board, userId, problemId).Cell).Claim;

        // Its holder and whose it is
        return (claim?.Holder.Id, claim?.IsOwn);
    }

    /// <summary>
    /// Builds the claims a test expects, by the student and the problem whose grade each is on.
    /// </summary>
    /// <param name="claims">Each claimed grade's student and problem, and the grader holding it.</param>
    /// <returns>The claims.</returns>
    private static Dictionary<(Guid StudentId, Guid ProblemId), Guid> Holding(
        params (Guid StudentId, Guid ProblemId, Guid GraderId)[] claims) =>
        // Keyed by grade
        claims.ToDictionary(claim => (claim.StudentId, claim.ProblemId), claim => claim.GraderId);

    /// <summary>
    /// Reads the holder of every claim standing, by the student and the problem whose grade it is on.
    /// </summary>
    /// <returns>Each claimed grade's student and problem, and the grader holding it.</returns>
    private Task<Dictionary<(Guid StudentId, Guid ProblemId), Guid>> ReadHoldersAsync() =>
        // Every claim, keyed by grade
        QueryValueAsync(context => context.HostedGradeClaims
            .Select(claim => new { claim.Entry.UserId, claim.ProblemId, claim.GraderId })
            .ToDictionaryAsync(claim => (StudentId: claim.UserId, claim.ProblemId), claim => claim.GraderId));
}

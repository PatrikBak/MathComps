using MathComps.Domain.Contracts.Admin;
using MathComps.Domain.EfCoreEntities;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static MathComps.Infrastructure.Tests.TestInfrastructure.HostedSeed;

namespace MathComps.Infrastructure.Tests.ResultsMails;

/// <summary>
/// Integration tests for the results mail against a real PostgreSQL database, driven through the grading writes
/// that queue it: which write mails a student that their round is graded, which mails nobody, and what the mail
/// carries.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class ResultsMailPostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IAdminGradingService>(fixture)
{
    /// <summary>
    /// The competition the closed group's round ran under.
    /// </summary>
    private const string ClosedPath = "mathcomps-advanced-september";

    /// <summary>
    /// When every seeded clock started, days before the closed group closed.
    /// </summary>
    private static readonly DateTimeOffset _startedAt = new(2026, 9, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// When every seeded grade was given, a day after the closed group closed.
    /// </summary>
    private static readonly DateTimeOffset _gradedAt = _startedAt.AddDays(6);

    /// <summary>
    /// When the open group closes: just before midnight of 7 December in Bratislava, far enough ahead to stay open
    /// whenever the tests run.
    /// </summary>
    private static readonly DateTimeOffset _openClosesAt = new(2099, 12, 7, 22, 59, 59, TimeSpan.Zero);

    /// <summary>
    /// The grader finalizing.
    /// </summary>
    private readonly Guid _graderId = Guid.CreateVersion7();

    /// <summary>
    /// A student of the closed round, who wrote about its first two problems and never about its third.
    /// </summary>
    private readonly Guid _studentId = Guid.CreateVersion7();

    /// <summary>
    /// A classmate in the closed round, who wrote about the same two problems.
    /// </summary>
    private readonly Guid _classmateId = Guid.CreateVersion7();

    /// <summary>
    /// A student of the closed round whose account was deleted, who wrote about its first problem.
    /// </summary>
    private readonly Guid _deletedId = Guid.CreateVersion7();

    /// <summary>
    /// A student of the open round, who wrote about its one problem.
    /// </summary>
    private readonly Guid _earlyId = Guid.CreateVersion7();

    /// <summary>
    /// The closed round's first problem.
    /// </summary>
    private readonly Guid _firstId = Guid.CreateVersion7();

    /// <summary>
    /// The closed round's second problem.
    /// </summary>
    private readonly Guid _secondId = Guid.CreateVersion7();

    /// <summary>
    /// The closed round's third problem, which nobody wrote about.
    /// </summary>
    private readonly Guid _thirdId = Guid.CreateVersion7();

    /// <summary>
    /// The open round's one problem.
    /// </summary>
    private readonly Guid _openProblemId = Guid.CreateVersion7();

    /// <summary>
    /// The student's entry into the closed round.
    /// </summary>
    private readonly Guid _studentEntryId = Guid.CreateVersion7();

    /// <summary>
    /// The classmate's entry into the closed round.
    /// </summary>
    private readonly Guid _classmateEntryId = Guid.CreateVersion7();

    /// <summary>
    /// The deleted account's entry into the closed round.
    /// </summary>
    private readonly Guid _deletedEntryId = Guid.CreateVersion7();

    /// <summary>
    /// The open round's student's entry.
    /// </summary>
    private readonly Guid _earlyEntryId = Guid.CreateVersion7();

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The reader of the organizations' lists: when a student started preparing the competitions
        services.AddOrganizationMembers();

        // The grading writes the mail joins
        services.AddScoped<IAdminGradingService, AdminGradingService>();

        // The note window a grade waits out before it can go final
        services.AddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // No grace past an entry's end, every seeded entry having ended long ago
        services.Configure<HostedNoteWindowOptions>(options => options.GraceMinutes = 0);

        // The names and addresses the competitions go by
        services.AddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();

        // The test site the mail links into
        services.AddSiteSettings(new ConfigurationBuilder().AddInMemoryCollection(TestSite.Configuration).Build());

        // The writer of the mail under test
        services.AddScoped<IResultsMailWriter, ResultsMailWriter>();
    }

    /// <summary>
    /// The student is mailed once the last problem they wrote about goes final, and not before. The third problem,
    /// never written about, holds nothing back. The mail carries their total, the mark less half the help summed,
    /// and links their round's page.
    /// </summary>
    [Fact]
    public Task The_grade_that_leaves_nothing_owed_mails_the_student() => RunTestAsync(async service =>
    {
        // Both of the student's grades marked, neither final
        await SeedGradesAsync(
            NewGrade(_studentEntryId, _firstId, _graderId, mark: 4, help: 1, isFinal: false, _gradedAt),
            NewGrade(_studentEntryId, _secondId, _graderId, mark: 6, help: 0, isFinal: false, _gradedAt));

        // The first problem made final
        await service.UpdateGradeAsync(_graderId, _firstId, _studentId, new UpdateGradeRequest(IsFinal: true));

        // The second still owed, so nobody is mailed
        Assert.Empty(await ReadMailsAsync());

        // The second problem made final
        await service.UpdateGradeAsync(_graderId, _secondId, _studentId, new UpdateGradeRequest(IsFinal: true));

        // The one mail
        var mail = Assert.Single(await ReadMailsAsync());

        // Addressed to the student
        Assert.Equal("student@example.com", mail.RecipientAddress);

        // The student's total, three and a half plus six
        Assert.Contains($">{Line("total", new { total = "9.5" })}<", mail.Html);

        // The link to the student's round page in Slovak
        Assert.Contains($"href=\"{await RoundLinkAsync(ClosedPath, Language.SK)}\"", mail.Html);
    });

    /// <summary>
    /// Making a problem final for several students mails only those it leaves with nothing owed: the classmate still
    /// waits on the first problem.
    /// </summary>
    [Fact]
    public Task Finalizing_a_problem_mails_only_the_students_it_completes() => RunTestAsync(async service =>
    {
        // The student's first problem already final, the classmate's not, and neither's second
        await SeedGradesAsync(
            NewGrade(_studentEntryId, _firstId, _graderId, mark: 4, help: 0, isFinal: true, _gradedAt),
            NewGrade(_studentEntryId, _secondId, _graderId, mark: 6, help: 0, isFinal: false, _gradedAt),
            NewGrade(_classmateEntryId, _firstId, _graderId, mark: 3, help: 0, isFinal: false, _gradedAt),
            NewGrade(_classmateEntryId, _secondId, _graderId, mark: 5, help: 0, isFinal: false, _gradedAt));

        // The second problem made final for both
        await service.FinalizeGradesAsync(_graderId, _secondId, [_studentId, _classmateId]);

        // The student alone mailed
        Assert.Equal(["student@example.com"], (await ReadMailsAsync()).Select(mail => mail.RecipientAddress));
    });

    /// <summary>
    /// Making a problem final again, over a student whose grades are all final already, mails that student nothing
    /// more: only the students whose grade the press turns final are weighed.
    /// </summary>
    [Fact]
    public Task A_student_already_done_is_not_mailed_again() => RunTestAsync(async service =>
    {
        // The student's grades all final, the classmate's second still owed
        await SeedGradesAsync(
            NewGrade(_studentEntryId, _firstId, _graderId, mark: 4, help: 0, isFinal: true, _gradedAt),
            NewGrade(_studentEntryId, _secondId, _graderId, mark: 6, help: 0, isFinal: true, _gradedAt),
            NewGrade(_classmateEntryId, _firstId, _graderId, mark: 3, help: 0, isFinal: true, _gradedAt),
            NewGrade(_classmateEntryId, _secondId, _graderId, mark: 5, help: 0, isFinal: false, _gradedAt));

        // The second problem made final for both
        await service.FinalizeGradesAsync(_graderId, _secondId, [_studentId, _classmateId]);

        // The classmate alone mailed
        Assert.Equal(["classmate@example.com"], (await ReadMailsAsync()).Select(mail => mail.RecipientAddress));
    });

    /// <summary>
    /// Correcting a mark the graders already made final, on a student owed nothing more, mails nobody again.
    /// </summary>
    [Fact]
    public Task Correcting_a_final_mark_mails_nobody() => RunTestAsync(async service =>
    {
        // Both of the student's grades final
        await SeedGradesAsync(
            NewGrade(_studentEntryId, _firstId, _graderId, mark: 4, help: 0, isFinal: true, _gradedAt),
            NewGrade(_studentEntryId, _secondId, _graderId, mark: 6, help: 0, isFinal: true, _gradedAt));

        // The second mark lowered, the grade staying final
        await service.UpdateGradeAsync(
            _graderId, _secondId, _studentId, new UpdateGradeRequest(new GradeMarkChange(5)));

        // Nobody mailed
        Assert.Empty(await ReadMailsAsync());
    });

    /// <summary>
    /// A student whose account was deleted is mailed nothing when the graders finish with them.
    /// </summary>
    [Fact]
    public Task A_deleted_account_is_mailed_nothing() => RunTestAsync(async service =>
    {
        // The deleted account's one grade marked
        await SeedGradesAsync(
            NewGrade(_deletedEntryId, _firstId, _graderId, mark: 2, help: 0, isFinal: false, _gradedAt));

        // The deleted account's grade made final
        await service.FinalizeGradesAsync(_graderId, _firstId, [_deletedId]);

        // Nobody mailed
        Assert.Empty(await ReadMailsAsync());
    });

    /// <summary>
    /// A round still open keeps its problems off Discord until the day it closes, which its mail names as
    /// Bratislava's clock gives it. A round already closed opens them.
    /// </summary>
    [Fact]
    public Task Only_an_open_rounds_mail_names_the_day_it_closes() => RunTestAsync(async service =>
    {
        // The open round's student and the closed round's, each with one problem left to make final
        await SeedGradesAsync(
            NewGrade(_earlyEntryId, _openProblemId, _graderId, mark: 5, help: 0, isFinal: false, _gradedAt),
            NewGrade(_studentEntryId, _firstId, _graderId, mark: 4, help: 0, isFinal: true, _gradedAt),
            NewGrade(_studentEntryId, _secondId, _graderId, mark: 6, help: 0, isFinal: false, _gradedAt));

        // The open round's problem made final
        await service.FinalizeGradesAsync(_graderId, _openProblemId, [_earlyId]);

        // The closed round's last problem made final
        await service.FinalizeGradesAsync(_graderId, _secondId, [_studentId]);

        // The mails queued
        var mails = await ReadMailsAsync();

        // The open round's student told the problems wait for 7 December
        Assert.Contains(
            $">{Line("discordBeforeClose", new { date = "7. 12." })}<",
            Assert.Single(mails, mail => mail.RecipientAddress == "early@example.com").Html);

        // The closed round's student told they are open
        Assert.Contains(
            $">{Line("discordAfterClose")}<",
            Assert.Single(mails, mail => mail.RecipientAddress == "student@example.com").Html);
    });

    /// <inheritdoc/>
    protected override async Task SeedDataAsync(MathCompsDbContext context)
    {
        // The grader and the students
        var deleted = NewUser(_deletedId, "Deleted");
        context.Users.AddRange(
            NewUser(_graderId, "Grader"),
            NewUser(_studentId, "Student"),
            NewUser(_classmateId, "Classmate"),
            deleted,
            NewUser(_earlyId, "Early"));

        // Everybody written to in Slovak
        foreach (var user in context.Users.Local)
            user.CountryCode = "SK";

        // The deleted account gone
        deleted.IsDeleted = true;

        // The one season both rounds sit in
        var season = new Season { Id = Guid.NewGuid(), StartYear = 2026, EditionNumber = 76 };
        context.Seasons.Add(season);

        // The root the site's own competitions hang off
        CompetitionTreeSeed.Root(context, "mathcomps", 100);

        // The closed group, with its round of three problems
        var closed = NewGroup(context, "mc-closed", _startedAt.AddDays(-5), _startedAt.AddDays(5));
        var closedRoundId = Guid.CreateVersion7();
        NewRound(context, season, closed, closedRoundId, ClosedPath, _firstId, _secondId, _thirdId);

        // The open group, with its round of one problem
        var open = NewGroup(context, "mc-open", _startedAt.AddDays(-5), _openClosesAt);
        var openRoundId = Guid.CreateVersion7();
        NewRound(context, season, open, openRoundId, "mathcomps-advanced-october", _openProblemId);

        // Each student's entry, under the id the tests address it by
        Enter(context, _studentEntryId, _studentId, closedRoundId);
        Enter(context, _classmateEntryId, _classmateId, closedRoundId);
        Enter(context, _deletedEntryId, _deletedId, closedRoundId);
        Enter(context, _earlyEntryId, _earlyId, openRoundId);

        // What each wrote about, ten minutes into their clock
        Converse(context, _studentId, _firstId);
        Converse(context, _studentId, _secondId);
        Converse(context, _classmateId, _firstId);
        Converse(context, _classmateId, _secondId);
        Converse(context, _deletedId, _firstId);
        Converse(context, _earlyId, _openProblemId);

        // Save seeded data
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Tracks one student's entry under a chosen id.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="entryId">The entry's id.</param>
    /// <param name="userId">The student.</param>
    /// <param name="roundId">The round entered.</param>
    private static void Enter(MathCompsDbContext context, Guid entryId, Guid userId, Guid roundId)
    {
        // The entry, its clock started with everybody else's
        var entry = NewEntry(userId, roundId, _startedAt);
        entry.Id = entryId;

        // Tracked
        context.HostedEntries.Add(entry);
    }

    /// <summary>
    /// Tracks one conversation a student started ten minutes into their clock, which their entry counts.
    /// </summary>
    /// <param name="context">The seeding context.</param>
    /// <param name="userId">The student.</param>
    /// <param name="problemId">The problem it is about.</param>
    private static void Converse(MathCompsDbContext context, Guid userId, Guid problemId) =>
        // The conversation, inside the clock
        NewConversation(context, Guid.CreateVersion7(), userId, problemId, _startedAt.AddMinutes(10));

    /// <summary>
    /// Saves grades as a test sets them up.
    /// </summary>
    /// <param name="grades">The grades.</param>
    /// <returns>A task representing the save.</returns>
    private Task SeedGradesAsync(params HostedGrade[] grades) => QueryAsync(async context =>
    {
        // The grades
        context.HostedGrades.AddRange(grades);

        // Saved
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Writes one line of the mail the way a Slovak student reads it.
    /// </summary>
    /// <param name="key">The line's key.</param>
    /// <param name="arguments">The line's arguments, if it takes any.</param>
    /// <returns>The line.</returns>
    private static string Line(string key, object? arguments = null) =>
        // The line in Slovak
        new LocalizedCopy(Language.SK, "resultsMail").Format(key, arguments);

    /// <summary>
    /// Reads every mail queued.
    /// </summary>
    /// <returns>The mails.</returns>
    private Task<List<OutgoingMail>> ReadMailsAsync() =>
        // Every row of the outbox
        QueryValueAsync(context => context.OutgoingMails.AsNoTracking().ToListAsync());

    /// <summary>
    /// Builds the address of a round's page in one language, the way it stands in an HTML attribute.
    /// </summary>
    /// <param name="competitionPath">The path of the competition the round ran under.</param>
    /// <param name="language">The language.</param>
    /// <returns>The address.</returns>
    private async Task<string> RoundLinkAsync(string competitionPath, Language language)
    {
        // The taxonomy as it stands, which gives the node its slug
        var registry = await ReadRegistryAsync();

        // The node's slug in the language with the season's year, on the test site
        return new SiteLinks(TestSite.Url, language).Competition(
            HostedRoundSlug.Build(registry.GetNodeUrlSlugs(competitionPath)[language], 2026));
    }
}

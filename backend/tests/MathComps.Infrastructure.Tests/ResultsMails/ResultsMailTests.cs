using MathComps.Domain.Localization;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Infrastructure.Tests.TestInfrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.ResultsMails;

/// <summary>
/// Tests for the mail about a graded round as it is written: the whole mail as it looks, while the round is still
/// open and once it has closed. The round is named from the taxonomy, whose hosted names the migrations leave in the
/// database.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class ResultsMailTests(PostgresContainerFixture fixture) : PostgresTestBase<IResultsMailWriter>(fixture)
{
    /// <summary>
    /// When every mail here is written: before the October round closes, and long after last school year's warm-up for
    /// school round A did.
    /// </summary>
    private static readonly DateTimeOffset _now = new(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The shapes of mail a snapshot is kept of.
    /// </summary>
    public enum MailScenario
    {
        /// <summary>
        /// A round still open, which the mail names the closing day of, and a total with a half point in it.
        /// </summary>
        BeforeClose,

        /// <summary>
        /// A round already closed and run at no level, to a student with no name, and a total of whole points carrying
        /// a decimal place, as half points summing to a whole do.
        /// </summary>
        AfterClose,
    }

    /// <summary>
    /// Every scenario in every language.
    /// </summary>
    public static TheoryData<MailScenario, Language> Scenarios =>
        // Each scenario paired with each language
        LanguageTheories.EveryCaseInEveryLanguage<MailScenario>();

    /// <summary>
    /// The mail as it renders, one snapshot per scenario and language. The snapshots in Snapshots/ open in a
    /// browser, and a change to the mail shows up as their diff.
    /// </summary>
    /// <param name="scenario">The shape of the mail.</param>
    /// <param name="language">The language the mail is written in.</param>
    /// <returns>The comparison with the committed snapshot.</returns>
    [Theory]
    [MemberData(nameof(Scenarios))]
    public Task The_mail_as_it_renders(MailScenario scenario, Language language) => RunTestAsync(async writer =>
    {
        // The mail the scenario describes
        var mail = await writer.WriteAsync(ScenarioEntry(scenario, language), _now);

        // The document against its snapshot
        await Verify(mail.Html, "html").UseDirectory("Snapshots").UseParameters(scenario, language);
    });

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The taxonomy the round is named from
        services.AddLocalization();

        // The test site the mail links into
        services.AddSiteSettings(new ConfigurationBuilder().AddInMemoryCollection(TestSite.Configuration).Build());

        // The writer under test
        services.AddScoped<IResultsMailWriter, ResultsMailWriter>();
    }

    /// <inheritdoc/>
    protected override Task SeedDataAsync(MathCompsDbContext context) =>
        // The mail reads nothing but the taxonomy, whose hosted names the migrations seed
        Task.CompletedTask;

    /// <summary>
    /// Builds the entry a mail of one scenario is written about.
    /// </summary>
    /// <param name="scenario">The shape of the mail.</param>
    /// <param name="language">The language the mail is written in.</param>
    /// <returns>The completed entry.</returns>
    private static CompletedEntry ScenarioEntry(MailScenario scenario, Language language)
    {
        // A country whose students are written to in the language
        var countryCode = language switch
        {
            Language.SK => "SK",
            Language.CS => "CZ",
            Language.EN => "HU",
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown language")
        };

        // The scenario's student, round, total and close, each close a minute before midnight in Bratislava
        return scenario switch
        {
            MailScenario.BeforeClose => new CompletedEntry(
                "pavel@example.com",
                countryCode,
                "Pavel",
                "mathcomps-intermediate-october",
                2026,
                14.5m,
                new DateTimeOffset(2026, 11, 2, 22, 59, 0, TimeSpan.Zero)),
            MailScenario.AfterClose => new CompletedEntry(
                "student@example.com",
                countryCode,
                null,
                "mathcomps-special-school_a",
                2025,
                18.0m,
                new DateTimeOffset(2025, 12, 1, 22, 59, 0, TimeSpan.Zero)),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown scenario")
        };
    }
}

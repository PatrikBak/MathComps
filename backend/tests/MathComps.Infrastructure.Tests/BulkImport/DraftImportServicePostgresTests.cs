using MathComps.Infrastructure.Tests.TestInfrastructure;
using System.Collections.Immutable;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.BulkImport;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Storage;
using MathComps.Shared.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Microsoft.Extensions.Options.Options;
using MathComps.Domain.Localization;
using MathComps.Domain.Taxonomy;

namespace MathComps.Infrastructure.Tests.BulkImport;

/// <summary>
/// Integration tests for <see cref="DraftImportService"/> against a real Postgres database, starting from an empty
/// schema so every run exercises the create path. These pin the behaviours a pure test can't reach: the taxonomy
/// chain is created with structural fields (path, sort order, sort path) sourced from the registry, a re-import is
/// idempotent (overwrite in place, no duplicate rows), a translation attaches without disturbing the original,
/// images are uploaded under the slug-based key with their refs rewritten into the stored markdown, a dry run
/// reports what the real import then does and keeps none of it, and a refused or failed import keeps nothing.
/// The R2 uploader is faked — no network — so the test asserts the keys and rewritten refs instead.
/// </summary>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
public class DraftImportServicePostgresTests(PostgresContainerFixture fixture)
    : PostgresTestBase<IDraftImportService>(fixture)
{
    /// <summary>
    /// The slug the csmo-a-iii · 2024 problem 1 upserts on — keyed by the season's edition (2024 − 1950 = 74).
    /// </summary>
    private const string ProblemSlug = "74-csmo-a-iii-1";

    /// <summary>
    /// Records every upload so the image assertions can read the keys back without touching the network.
    /// </summary>
    private readonly RecordingFileUploader _uploader = new();

    /// <summary>
    /// A throwaway upload-ledger directory, unique per test instance so the tracker one test fills can't leak into
    /// another (xUnit builds a fresh instance per <c>[Fact]</c>).
    /// </summary>
    private readonly string _ledgerDirectory =
        Path.Combine(Path.GetTempPath(), $"bulkimport-ledgers-{Guid.NewGuid():N}");

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        // The recording fake stands in for R2. The tracker wraps it (real change-detection against a throwaway
        // ledger), and the import depends on the tracker — registered here because the bulk-import host owns it,
        // not shared infrastructure.
        services.AddSingleton<ITrackedFileUploader>(_ => new TrackedFileUploader(
            _uploader, Create(new UploadLedgerOptions { LedgerDirectory = _ledgerDirectory })));

        // The tested service
        services.AddBulkImport();

        // The import takes its uploader lazily.
        services.AddTransient(typeof(Lazy<>), typeof(LazyService<>));
    }

    /// <inheritdoc/>
    protected override Task SeedDataAsync(MathCompsDbContext context) =>
        // Start empty — the import creates the whole taxonomy chain from the draft + registry.
        Task.CompletedTask;

    /// <summary>
    /// A net-new draft creates the whole taxonomy chain and the problem, with structural fields sourced from the
    /// registry and the season's edition derived as year − 1950.
    /// </summary>
    [Fact]
    public Task A_net_new_draft_creates_the_whole_chain() => RunTestAsync(async service =>
    {
        // Import one Slovak-original problem with a statement and a solution.
        var result = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement", "solution"))], Path.GetTempPath());

        // Every taxonomy entity is newly created.
        Assert.All(result.Findings.Entities, entity => Assert.Equal(ResolutionAction.Create, entity.Action));
        Assert.Equal(1, CountOf(result, ResolutionAction.Create));

        // Every created row carries the fields the registry and draft dictate.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // Every node on the path carries its registry sort order.
            foreach (var path in new[] { "csmo", "csmo-a", "csmo-a-iii" })
            {
                var node = await context.Competitions.SingleAsync(entity => entity.Path == path);
                Assert.Equal(metadata.Shared.SortOrder(path), node.SortOrder);
            }

            // The season's edition is the shared ročník derived from its start year.
            var season = await context.Seasons.SingleAsync(entity => entity.StartYear == 2024);
            Assert.Equal(2024 - 1950, season.EditionNumber);

            // The round carries the draft's date.
            var round = await context.Rounds.SingleAsync();
            Assert.Equal(RoundDate, round.Date);

            // The problem is numbered and slugged.
            var problem = await context.Problems.SingleAsync();
            Assert.Equal(ProblemSlug, problem.Slug);
            Assert.Equal(1, problem.Number);

            // Two text rows landed — statement and solution.
            var texts = await context.ProblemTexts.Where(text => text.ProblemId == problem.Id).ToListAsync();
            Assert.Equal(2, texts.Count);

            // Both are Slovak originals.
            Assert.All(texts, text => Assert.True(text.IsOriginal));
            Assert.All(texts, text => Assert.Equal(Language.SK, text.Language));

            // Each half carries its own markdown.
            Assert.Equal("statement", StatementOf(texts).MarkdownText);
            Assert.Equal("solution", SolutionOf(texts).MarkdownText);

            // The author row is created once, with the registry name.
            var author = await context.Authors.SingleAsync();
            Assert.Equal("Jaromír Šimša", author.Name);

            // It's linked to the problem, ordered first.
            var problemAuthor = await context.ProblemAuthors.SingleAsync();
            Assert.Equal(author.Id, problemAuthor.AuthorId);
            Assert.Equal(1, problemAuthor.Ordinal);
        });
    });

    /// <summary>
    /// Re-importing the same problem overwrites its text in place: the markdown updates, but no duplicate problem,
    /// text or author rows appear, and the second run reports every taxonomy entity as reused.
    /// </summary>
    [Fact]
    public Task Re_importing_overwrites_in_place_without_duplicates() => RunTestAsync(async service =>
    {
        // Import the problem.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "first"))], Path.GetTempPath());

        // Re-import it with changed statement text.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "second"))], Path.GetTempPath());

        // The second run reuses the whole taxonomy and updates rather than inserts the problem.
        Assert.All(second.Findings.Entities, entity => Assert.Equal(ResolutionAction.Reuse, entity.Action));
        Assert.Equal(0, CountOf(second, ResolutionAction.Create));
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));

        // No rows were duplicated, and the statement now holds the second import's text.
        await QueryAsync(async context =>
        {
            // Exactly one of everything — the re-import didn't duplicate rows.
            Assert.Equal(1, await context.Problems.CountAsync());
            Assert.Equal(1, await context.ProblemAuthors.CountAsync());

            // The statement now carries the second import's text.
            var statement = await context.ProblemTexts.SingleAsync(text => text.DocumentType == DocumentType.Statement);
            Assert.Equal("second", statement.MarkdownText);
        });
    });

    /// <summary>
    /// The author's hints land as one document per language, and reading the row back through
    /// <see cref="HintsDocument"/> gives the ladder the draft carried, in order. A text without hints gets no such row,
    /// so the examiner's hint list is empty for it rather than a blank document.
    /// </summary>
    [Fact]
    public Task Hints_land_as_one_document_and_read_back_in_order() => RunTestAsync(async service =>
    {
        // Import one problem whose Slovak original carries a two-rung ladder, with an English translation that has none.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement", "solution", "first nudge", "the key idea"),
                Translation(Language.EN, "statement"))],
            Path.GetTempPath());

        // The Slovak ladder is one row, and the English text has none.
        await QueryAsync(async context =>
        {
            // Every hints row the import wrote.
            var rows = await context.ProblemTexts.Where(text => text.DocumentType == DocumentType.Hints).ToListAsync();

            // One row, Slovak, original, reading back as the ladder in the order it was written.
            var hints = Assert.Single(rows);
            Assert.Equal(Language.SK, hints.Language);
            Assert.True(hints.IsOriginal);
            Assert.Equal(["first nudge", "the key idea"], HintsDocument.Split(hints.MarkdownText));
        });
    });

    /// <summary>
    /// A grading note written in a translation's file lands as the problem's one note: an original row in that file's
    /// language, its body trimmed, while the translation's statement stays a translation.
    /// </summary>
    [Fact]
    public Task A_grading_note_in_a_translation_lands_as_the_problems_original_note() => RunTestAsync(async service =>
    {
        // Import a Slovak original and an English translation carrying the note.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement", "solution"),
                Translation(Language.EN, "statement") with { GradingNote = "\nNeeds a reason: the parity.\n" })],
            Path.GetTempPath());

        // The note is one English original, and the English statement is still a translation.
        await QueryAsync(async context =>
        {
            // Every English row the import wrote.
            var english = await context.ProblemTexts.Where(text => text.Language == Language.EN).ToListAsync();

            // The note, original and trimmed.
            var note = english.Single(text => text.DocumentType == DocumentType.GradingNote);
            Assert.True(note.IsOriginal);
            Assert.Equal("Needs a reason: the parity.", note.MarkdownText);

            // The statement beside it, a translation.
            Assert.False(StatementOf(english).IsOriginal);
        });
    });

    /// <summary>
    /// Re-importing the note a problem already holds, blank lines around it included, leaves the problem unchanged.
    /// </summary>
    [Fact]
    public Task Re_importing_the_same_grading_note_changes_nothing() => RunTestAsync(async service =>
    {
        // The draft, its note in the English translation with blank lines around it.
        ImmutableArray<DraftProblemContent> draft =
            [Problem(1,
                Original(Language.SK, "statement"),
                Translation(Language.EN, "statement") with { GradingNote = "\nenglish note\n" })];

        // Import it.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate, draft, Path.GetTempPath());

        // Import it again.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, draft, Path.GetTempPath());

        // The note reads unchanged, and so does the problem.
        Assert.Equal(DraftTextAction.UnchangedOriginal, second.Findings.TextResolutions
            .Single(text => text.DocumentType == DocumentType.GradingNote).Action);
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
    });

    /// <summary>
    /// A note moved to another language's file takes the new body and language into the one row the problem keeps,
    /// rather than leaving the old language's note beside the new one.
    /// </summary>
    [Fact]
    public Task A_grading_note_moved_to_another_language_keeps_one_row() => RunTestAsync(async service =>
    {
        // Import the note in the English translation.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement"),
                Translation(Language.EN, "statement") with { GradingNote = "english note" })],
            Path.GetTempPath());

        // Re-import with the note in the Slovak original instead.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement") with { GradingNote = "slovenská poznámka" },
                Translation(Language.EN, "statement"))],
            Path.GetTempPath());

        // The note half overwrites the stored one.
        Assert.Equal(DraftTextAction.OverwriteOriginal, second.Findings.TextResolutions
            .Single(text => text.DocumentType == DocumentType.GradingNote).Action);

        // One note row, now Slovak with the Slovak body.
        await QueryAsync(async context =>
        {
            // Every grading-note row there is.
            var notes = await context.ProblemTexts
                .Where(text => text.DocumentType == DocumentType.GradingNote)
                .ToListAsync();

            // A single one, in the language and with the body of the file now carrying it.
            var note = Assert.Single(notes);
            Assert.Equal(Language.SK, note.Language);
            Assert.Equal("slovenská poznámka", note.MarkdownText);
        });
    });

    /// <summary>
    /// An empty grading section takes the stored note away, whichever language it was in, and once it is gone the same
    /// empty section plans nothing more.
    /// </summary>
    [Fact]
    public Task An_empty_grading_section_removes_the_stored_note() => RunTestAsync(async service =>
    {
        // Import the note in the English translation.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement"),
                Translation(Language.EN, "statement") with { GradingNote = "english note" })],
            Path.GetTempPath());

        // The draft with an empty grading section in the Slovak original.
        ImmutableArray<DraftProblemContent> cleared =
            [Problem(1,
                Original(Language.SK, "statement") with { GradingNote = "\n\n" },
                Translation(Language.EN, "statement"))];

        // Re-import it.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, cleared, Path.GetTempPath());

        // The note half removes the stored note, and the problem counts as updated.
        Assert.Equal(DraftTextAction.RemoveGradingNote, second.Findings.TextResolutions
            .Single(text => text.DocumentType == DocumentType.GradingNote).Action);
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));

        // No note row is left.
        Assert.False(await QueryValueAsync(context =>
            context.ProblemTexts.AnyAsync(text => text.DocumentType == DocumentType.GradingNote)));

        // Re-import the same draft once more.
        var third = await ImportOpenAsync(service, CsmoTarget(), RoundDate, cleared, Path.GetTempPath());

        // With no note to remove, the section plans nothing and the problem is unchanged.
        Assert.DoesNotContain(third.Findings.TextResolutions, text => text.DocumentType == DocumentType.GradingNote);
        Assert.Equal(1, CountOf(third, ResolutionAction.Reuse));
    });

    /// <summary>
    /// A draft without a grading section leaves the stored note as it is, the way a draft without hints leaves the
    /// stored hints.
    /// </summary>
    [Fact]
    public Task A_draft_without_a_grading_section_leaves_the_stored_note() => RunTestAsync(async service =>
    {
        // Import the note in the English translation.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1,
                Original(Language.SK, "statement"),
                Translation(Language.EN, "statement") with { GradingNote = "english note" })],
            Path.GetTempPath());

        // Re-import with no grading section anywhere.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1, Original(Language.SK, "statement"), Translation(Language.EN, "statement"))],
            Path.GetTempPath());

        // The stored note is untouched.
        var note = await QueryValueAsync(context => context.ProblemTexts
            .SingleAsync(text => text.DocumentType == DocumentType.GradingNote));
        Assert.Equal("english note", note.MarkdownText);
    });

    /// <summary>
    /// Re-importing byte-identical content changes nothing: the problem counts as unchanged rather than updated,
    /// every text reports unchanged, and the stored row's modified timestamp isn't bumped.
    /// </summary>
    [Fact]
    public Task Re_importing_identical_content_changes_nothing() => RunTestAsync(async service =>
    {
        // Import a problem.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // Read back its statement's modified timestamp.
        var firstModified = await QueryValueAsync(context => context.ProblemTexts
            .Where(text => text.DocumentType == DocumentType.Statement)
            .Select(text => text.DateModified)
            .SingleAsync());

        // Re-import the exact same content.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // Nothing moved — the problem counts unchanged, not updated, and every text reports unchanged.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        Assert.All(second.Findings.TextResolutions, text =>
            Assert.True(text.Action is DraftTextAction.UnchangedOriginal or DraftTextAction.UnchangedTranslation));

        // The stored row was left alone — its DateModified didn't advance.
        var secondModified = await QueryValueAsync(context => context.ProblemTexts
            .Where(text => text.DocumentType == DocumentType.Statement)
            .Select(text => text.DateModified)
            .SingleAsync());
        Assert.Equal(firstModified, secondModified);
    });

    /// <summary>
    /// A re-import that changes one language's body overwrites only that text and leaves the other untouched — the
    /// problem still counts as updated because something moved.
    /// </summary>
    [Fact]
    public Task Changing_one_language_overwrites_only_that_text() => RunTestAsync(async service =>
    {
        // Import a Slovak original plus an English translation.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1, Original(Language.SK, "sk"), Translation(Language.EN, "en"))], Path.GetTempPath());

        // Re-import with only the Slovak body changed.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1, Original(Language.SK, "sk-new"), Translation(Language.EN, "en"))], Path.GetTempPath());

        // Something moved, so the problem counts as updated.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        Assert.Equal(0, CountOf(second, ResolutionAction.Reuse));

        // The Slovak statement was overwritten; the English one was recognised as unchanged.
        Assert.Equal(
            DraftTextAction.OverwriteOriginal,
            second.Findings.TextResolutions.Single(text => text.Language == Language.SK).Action);
        Assert.Equal(
            DraftTextAction.UnchangedTranslation,
            second.Findings.TextResolutions.Single(text => text.Language == Language.EN).Action);
    });

    /// <summary>
    /// Re-importing a draft whose <c>_meta</c> date was corrected updates the round's stored date in place: the
    /// round reports the update action and the row's date moves to the draft's new value.
    /// </summary>
    [Fact]
    public Task Re_importing_with_a_changed_date_updates_the_round() => RunTestAsync(async service =>
    {
        // Import the problem under the original round date.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // Re-import the identical draft under a corrected, later date.
        var correctedDate = new DateOnly(2024, 4, 1);
        var second = await ImportOpenAsync(service,
            CsmoTarget(), correctedDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // The round reports the date update distinctly from the quiet reuse path.
        var round = second.Findings.Entities.Single(entity => entity.EntityKind == "round");
        Assert.Equal(ResolutionAction.Update, round.Action);

        // The stored date actually moved to the corrected value.
        await QueryAsync(async context =>
            Assert.Equal(correctedDate, (await context.Rounds.SingleAsync()).Date));
    });

    /// <summary>
    /// A draft naming an embargo stamps it on the round it creates, which is the whole of how a round is loaded
    /// ahead of the day it opens.
    /// </summary>
    [Fact]
    public Task Importing_a_draft_with_an_embargo_stamps_the_round() => RunTestAsync(async service =>
    {
        // The instant the round is meant to open.
        var opensAt = new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero);

        // Import the problem under that embargo.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, opensAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath(), dryRun: false);

        // The round carries it, so the archive will start serving it on its own once the instant passes.
        await QueryAsync(async context =>
            Assert.Equal(opensAt, (await context.Rounds.SingleAsync()).VisibleSince));
    });

    /// <summary>
    /// Re-importing a draft that no longer names an embargo lifts the stored one. The draft owns the round's
    /// visibility outright, so dropping the field is how a round is opened early, not a request to leave it be.
    /// </summary>
    [Fact]
    public Task Re_importing_without_an_embargo_lifts_the_stored_one() => RunTestAsync(async service =>
    {
        // Import the problem under an embargo.
        await service.ImportAsync(
            CsmoTarget(),
            new DraftRound(
                RoundDate, new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero), SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath(), dryRun: false);

        // Re-import the identical draft with the field dropped from _meta.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // The round reports the change rather than quietly reusing the row.
        var round = second.Findings.Entities.Single(entity => entity.EntityKind == "round");
        Assert.Equal(ResolutionAction.Update, round.Action);

        // The embargo is gone, so the round is open.
        await QueryAsync(async context =>
            Assert.Null((await context.Rounds.SingleAsync()).VisibleSince));
    });

    /// <summary>
    /// A draft naming a solutions date stamps it on the round, and a re-import that drops it shows the solutions at
    /// once. The draft owns the date the way it owns the embargo, so the round holds whatever the latest draft says.
    /// </summary>
    [Fact]
    public Task A_draft_owns_the_rounds_solutions_date() => RunTestAsync(async service =>
    {
        // The instant the round's solutions are meant to show.
        var solutionsShowAt = new DateTimeOffset(2027, 1, 19, 23, 0, 0, TimeSpan.Zero);

        // Import the problem with its solutions held until then.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, VisibleSince: null, solutionsShowAt),
            [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath(), dryRun: false);

        // The round carries the date.
        await QueryAsync(async context =>
            Assert.Equal(solutionsShowAt, (await context.Rounds.SingleAsync()).SolutionsVisibleSince));

        // Re-import the identical draft with the field dropped from _meta.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // The round reports the change rather than quietly reusing the row.
        var round = second.Findings.Entities.Single(entity => entity.EntityKind == "round");
        Assert.Equal(ResolutionAction.Update, round.Action);

        // The date is gone, so the solutions show.
        await QueryAsync(async context =>
            Assert.Null((await context.Rounds.SingleAsync()).SolutionsVisibleSince));
    });

    /// <summary>
    /// A draft moving the embargo of a round the site runs itself is refused. The group's closing instant is what
    /// actually holds those problems back, so writing the draft's over it would open a live competition to
    /// everybody who can sign in, and the entry it charges would buy them nothing.
    /// </summary>
    [Fact]
    public Task Importing_over_a_hosted_rounds_embargo_is_refused() => RunTestAsync(async service =>
    {
        // When the group closes, which is also the embargo its round carries.
        var closesAt = new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero);

        // Import the problem under that embargo.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath(), dryRun: false);

        // The group taking the round over on a one-problem paper, the way a declaration does.
        await HostTheRoundAsync(closesAt, problemCount: 1);

        // Re-import the identical draft with the embargo moved an hour on.
        var outcome = Assert.IsType<DraftImportFinished>(await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt.AddHours(1), SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath(), dryRun: false));

        // Refused, naming the instant the round keeps beside the one the draft asked for.
        Assert.Equal(
            new HostedEmbargoDisagreement(closesAt, closesAt.AddHours(1)), outcome.Findings.HostedEmbargoDisagreement);

        // And the round still carries the instant the group declared.
        await QueryAsync(async context =>
            Assert.Equal(closesAt, (await context.Rounds.SingleAsync()).VisibleSince));
    });

    /// <summary>
    /// A draft that would leave a round the site runs itself holding a different number of problems than its group
    /// announces is refused, and nothing is written.
    /// </summary>
    [Fact]
    public Task Importing_a_draft_short_of_the_groups_problem_count_is_refused() => RunTestAsync(async service =>
    {
        // When the group closes, which is also the embargo its round carries.
        var closesAt = new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero);

        // Import the round's first problem under that embargo.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "first"))], Path.GetTempPath(), dryRun: false);

        // The group taking the round over on a two-problem paper, the way a declaration does.
        await HostTheRoundAsync(closesAt, problemCount: 2);

        // Re-import the first problem alone, which would leave the round one short of the announced paper.
        var outcome = Assert.IsType<DraftImportFinished>(await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "corrected"))], Path.GetTempPath(), dryRun: false));

        // Refused, with both numbers.
        Assert.Equal(new HostedGroupCountDisagreement(1, 2), outcome.Findings.HostedGroupCountDisagreement);

        // And the round still holds exactly what it did, body included.
        var stored = await QueryValueAsync(async context =>
            (await context.ProblemTexts.SingleAsync()).MarkdownText);
        Assert.Equal("first", stored);
    });

    /// <summary>
    /// Adding the problem a hosted round is still missing brings it up to the number its group announces, so the
    /// import lands.
    /// </summary>
    [Fact]
    public Task Importing_the_draft_that_completes_a_hosted_rounds_paper_is_allowed() => RunTestAsync(async service =>
    {
        // When the group closes, which is also the embargo its round carries.
        var closesAt = new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero);

        // Import the round's first problem under that embargo.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "first"))], Path.GetTempPath(), dryRun: false);

        // The group taking the round over on a two-problem paper, the way a declaration does.
        await HostTheRoundAsync(closesAt, problemCount: 2);

        // Import the second problem, the one the announced paper is still waiting on.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(2, Original(Language.SK, "second"))], Path.GetTempPath(), dryRun: false);

        // The round now holds the paper its group announced.
        var held = await QueryValueAsync(context => context.Problems.CountAsync());
        Assert.Equal(2, held);
    });

    /// <summary>
    /// The first import into a round a declaration raised — one holding nothing yet, already in its group — lands
    /// when the draft carries the whole announced paper. This is the shape every real hosted import takes: the
    /// group goes on the site with its rounds empty, and the problems arrive afterwards.
    /// </summary>
    [Fact]
    public Task The_first_draft_filling_an_empty_hosted_round_lands() => RunTestAsync(async service =>
    {
        // When the group closes, which is also the embargo the declaration stamps on its empty round.
        var closesAt = new DateTimeOffset(2026, 9, 14, 18, 0, 0, TimeSpan.Zero);

        // The empty round a declaration leaves behind: taxonomy, season and a problem-less round in a group
        // announcing a two-problem paper.
        await QueryAsync(async context =>
        {
            // The season the round sits in.
            var season = new Season { Id = Guid.NewGuid(), StartYear = 2024, EditionNumber = 74 };
            context.Seasons.Add(season);

            // The group on the terms it runs.
            var group = new HostedGroup
            {
                Slug = "mc-2026-1",
                OpensAt = closesAt.AddDays(-14),
                ClosesAt = closesAt,
                ClockMinutes = 120,
                AllowsReentry = false,
                ProblemCount = 2,
            };
            context.HostedGroups.Add(group);

            // The round itself, carrying the group's closing instant as its embargo and holding no problems.
            context.Rounds.Add(new Round
            {
                CompetitionId = CompetitionTreeSeed.Chain(context, "csmo-a-iii").Id,
                SeasonId = season.Id,
                Date = RoundDate,
                VisibleSince = closesAt,
                HostedGroup = group,
            });

            // Submit changes.
            await context.SaveChangesAsync();
        });

        // Import the whole announced paper in one go.
        await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, closesAt, SolutionsVisibleSince: null),
            [Problem(1, Original(Language.SK, "first")), Problem(2, Original(Language.SK, "second"))],
            Path.GetTempPath(), dryRun: false);

        // The round now holds the paper its group announced.
        var held = await QueryValueAsync(context => context.Problems.CountAsync());
        Assert.Equal(2, held);
    });

    /// <summary>
    /// Re-importing an image-bearing problem unchanged is recognised as a no-op: the rewritten body reproduces
    /// exactly, so the text reports unchanged and the problem doesn't count as updated.
    /// </summary>
    [Fact]
    public Task Re_importing_an_image_problem_with_no_changes_is_unchanged() => RunTestAsync(async service =>
    {
        // A dedicated draft folder holding one SVG referenced by the statement.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "fig.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // Import the image problem.
        var problem = new DraftProblemContent(
            1, true, ["Author"], null, null, Proposal: null,
            [Original(Language.SK, "see ![f](images/fig.svg)")], ["fig.svg"]);
        await ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder);

        // Re-import the very same draft.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder);

        // The reproduced media body matches the stored one, so nothing counts as updated.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        Assert.All(second.Findings.TextResolutions, text =>
            Assert.True(text.Action is DraftTextAction.UnchangedOriginal or DraftTextAction.UnchangedTranslation));
    });

    /// <summary>
    /// A re-import that changes only the solution link counts the problem as updated, even though every text body is
    /// identical — the language-invariant field moved.
    /// </summary>
    [Fact]
    public Task Changing_only_the_solution_link_counts_as_updated() => RunTestAsync(async service =>
    {
        // Import without a solution link.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // Re-import the identical text, now carrying a solution link.
        var withLink = new DraftProblemContent(
            1, true, ["Jaromír Šimša"], "https://example.com/sol", null, Proposal: null,
            [Original(Language.SK, "same")], Images: []);
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, [withLink], Path.GetTempPath());

        // The link moved, so the problem counts as updated while its text reports unchanged.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        Assert.Equal(0, CountOf(second, ResolutionAction.Reuse));
        Assert.All(second.Findings.TextResolutions, text =>
            Assert.True(text.Action is DraftTextAction.UnchangedOriginal or DraftTextAction.UnchangedTranslation));

        // The problem stores the draft's link.
        var link = await QueryValueAsync(context =>
            context.Problems.Select(problem => problem.SolutionLink).SingleAsync());
        Assert.Equal("https://example.com/sol", link);
    });

    /// <summary>
    /// A re-import that omits the <c>solutionLink:</c> key (null) leaves the stored link untouched — protecting a link
    /// set by an earlier draft (or directly in the DB) from a link-less re-import.
    /// </summary>
    [Fact]
    public Task Absent_solution_link_leaves_existing_link_untouched() => RunTestAsync(async service =>
    {
        // Import the problem carrying a solution link.
        var withLink = new DraftProblemContent(
            1, true, ["Jaromír Šimša"], "https://example.com/sol", null, Proposal: null,
            [Original(Language.SK, "same")], Images: []);
        await ImportOpenAsync(service, CsmoTarget(), RoundDate, [withLink], Path.GetTempPath());

        // Re-import the identical text with no solutionLink key at all.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "same"))], Path.GetTempPath());

        // Nothing moved — the absent key is not a clear — and the link survives.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        await QueryAsync(async context =>
            Assert.Equal("https://example.com/sol", (await context.Problems.SingleAsync()).SolutionLink));
    });

    /// <summary>
    /// A re-import that changes only the author set counts the problem as updated, even though the text body is
    /// identical — the authors moved.
    /// </summary>
    [Fact]
    public Task Changing_only_the_authors_counts_as_updated() => RunTestAsync(async service =>
    {
        // Import with two authors.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [ProblemBy(1, ["Alice", "Bob"], Original(Language.SK, "same"))], Path.GetTempPath());

        // Re-import the identical text with their order flipped.
        var second = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [ProblemBy(1, ["Bob", "Alice"], Original(Language.SK, "same"))], Path.GetTempPath());

        // The author set moved, so the problem counts as updated while its text reports unchanged.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        Assert.Equal(0, CountOf(second, ResolutionAction.Reuse));
        Assert.Equal(
            DraftTextAction.UnchangedOriginal,
            second.Findings.TextResolutions.Single(text => text.DocumentType == DocumentType.Statement).Action);
    });

    /// <summary>
    /// A later draft that adds a translation onto an existing problem inserts the translation row and leaves the
    /// original's text and originality flag untouched.
    /// </summary>
    [Fact]
    public Task A_translation_attaches_without_touching_the_original() => RunTestAsync(async service =>
    {
        // Import the Slovak original.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "original"))], Path.GetTempPath());

        // Re-import it alongside a fresh Czech translation.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate,
            [Problem(1, Original(Language.SK, "original"), Translation(Language.CS, "preklad"))], Path.GetTempPath());

        // The original survived untouched and the Czech translation landed alongside it.
        await QueryAsync(async context =>
        {
            // Two statement rows now — the original plus the new translation.
            var statements = await context.ProblemTexts
                .Where(text => text.DocumentType == DocumentType.Statement)
                .ToListAsync();
            Assert.Equal(2, statements.Count);

            // The Slovak original is untouched and still flagged original.
            var original = statements.Single(text => text.Language == Language.SK);
            Assert.True(original.IsOriginal);
            Assert.Equal("original", original.MarkdownText);

            // The Czech translation is present and not flagged original.
            var translation = statements.Single(text => text.Language == Language.CS);
            Assert.False(translation.IsOriginal);
            Assert.Equal("preklad", translation.MarkdownText);
        });
    });

    /// <summary>
    /// A problem's image is uploaded under its slug and content hash, and its relative ref is rewritten into the stored
    /// markdown under the same name, dimensions carried in the query string.
    /// </summary>
    [Fact]
    public Task An_image_is_uploaded_and_its_ref_rewritten() => RunTestAsync(async service =>
    {
        // A dedicated draft folder holding one SVG referenced by the statement.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "incircle.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // Import a problem whose statement references that image.
        var statement = "see ![fig](images/incircle.svg)";
        var problem = new DraftProblemContent(
            1, true, ["Author"], null, null, Proposal: null, [Original(Language.SK, statement)], ["incircle.svg"]);
        var result = await ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder);

        // One image was uploaded, under the problems/ key its slug and bytes name.
        Assert.Equal(1, result.Uploads?.Uploaded);
        Assert.Equal(0, result.Uploads?.Skipped);
        var (_, key) = Assert.Single(_uploader.Uploads);
        Assert.Equal($"problems/{ProblemSlug}-bb746d85bbec85e7", key);

        // The stored markdown points at the same name, carrying the SVG's dimensions, with no relative ref left.
        await QueryAsync(async context =>
        {
            var stored = await context.ProblemTexts.SingleAsync(text => text.DocumentType == DocumentType.Statement);
            Assert.Equal(
                $"see ![fig](media:{ProblemSlug}-bb746d85bbec85e7?width=100&height=80)", stored.MarkdownText);
        });
    });

    /// <summary>
    /// Re-importing a draft whose image hasn't changed skips the re-upload: the import reports it uploaded the first
    /// time and skipped the second, and the inner uploader is only ever called once.
    /// </summary>
    [Fact]
    public Task Re_importing_an_unchanged_image_skips_the_upload() => RunTestAsync(async service =>
    {
        // A dedicated draft folder holding one SVG referenced by the statement.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-import-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "fig.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // The image problem the draft holds.
        var problem = new DraftProblemContent(
            1, true, ["Author"], null, null, Proposal: null,
            [Original(Language.SK, "see ![f](images/fig.svg)")], ["fig.svg"]);

        // Import it.
        var first = await ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder);

        // Re-import the very same draft.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder);

        // The first import uploads the image; the second recognises it as unchanged and skips it.
        Assert.Equal(1, first.Uploads?.Uploaded);
        Assert.Equal(0, first.Uploads?.Skipped);
        Assert.Equal(0, second.Uploads?.Uploaded);
        Assert.Equal(1, second.Uploads?.Skipped);

        // Only the first import's single upload ever left the process.
        Assert.Single(_uploader.Uploads);
    });

    /// <summary>
    /// Re-importing with the authors reordered swaps their ordinals without tripping the (problem, ordinal) unique
    /// index — the reconcile drops the old rows before re-adding — and leaves the author set the same size.
    /// </summary>
    [Fact]
    public Task Re_importing_with_reordered_authors_swaps_ordinals() => RunTestAsync(async service =>
    {
        // Import with two authors.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [ProblemBy(1, ["Alice", "Bob"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with their order flipped.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [ProblemBy(1, ["Bob", "Alice"], Original(Language.SK, "s"))], Path.GetTempPath());

        // No duplicate authors, and they now sit in the flipped order.
        await QueryAsync(async context =>
        {
            // Still exactly two distinct authors — no duplicate rows from the re-import.
            Assert.Equal(2, await context.Authors.CountAsync());

            // They now sit in the flipped order.
            Assert.Equal(["Bob", "Alice"], await AuthorNamesAsync(context));
        });
    });

    /// <summary>
    /// A re-import that omits the <c>authors:</c> key (null) leaves the stored authors untouched — protecting authors
    /// credited by an earlier draft from an author-less re-import (e.g. one attaching only a solution).
    /// </summary>
    [Fact]
    public Task Absent_authors_leave_existing_authors_untouched() => RunTestAsync(async service =>
    {
        // Import the problem credited to one author.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, ["Alice"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with no authors key at all.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, null, Original(Language.SK, "s"))], Path.GetTempPath());

        // Nothing moved — the absent key is not a clear — and the author survives.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        await QueryAsync(async context => Assert.Equal(["Alice"], await AuthorNamesAsync(context)));
    });

    /// <summary>
    /// A re-import with an explicit empty list clears the stored authors.
    /// </summary>
    [Fact]
    public Task An_empty_authors_list_clears_the_authors() => RunTestAsync(async service =>
    {
        // Import the problem credited to one author.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, ["Alice"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with an empty authors list.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, [], Original(Language.SK, "s"))], Path.GetTempPath());

        // The clear counts as an update and removes the join row.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(0, await context.ProblemAuthors.CountAsync()));
    });

    /// <summary>
    /// A re-import with a different author set replaces the stored authors wholesale (the draft is the source of
    /// truth), without tripping the (problem, ordinal) unique key — the reconcile drops the old rows before re-adding.
    /// </summary>
    [Fact]
    public Task A_changed_authors_list_replaces_the_set() => RunTestAsync(async service =>
    {
        // Import with one author.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, ["Alice"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with a different one.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemBy(1, ["Bob"], Original(Language.SK, "s"))], Path.GetTempPath());

        // The set moved, leaving exactly the new author.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(["Bob"], await AuthorNamesAsync(context)));
    });

    /// <summary>
    /// An author shared by two problems in one run is created once — the run-scoped cache reuses the row rather
    /// than inserting a duplicate that the unique author slug would reject.
    /// </summary>
    [Fact]
    public Task An_author_shared_across_problems_is_created_once() => RunTestAsync(async service =>
    {
        // Two problems in the same round, both crediting the same author.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
        [
            ProblemBy(1, ["Shared Author"], Original(Language.SK, "one")),
            ProblemBy(2, ["Shared Author"], Original(Language.SK, "two"))
        ], Path.GetTempPath());

        // One author row, linked from both problems.
        await QueryAsync(async context =>
        {
            Assert.Equal(1, await context.Authors.CountAsync());
            Assert.Equal(2, await context.ProblemAuthors.CountAsync());
        });
    });

    /// <summary>
    /// A draft whose original is in a different language than the stored original is refused rather than left to an
    /// opaque unique-index violation, and the stored original stays as it was.
    /// </summary>
    [Fact]
    public Task A_second_original_in_another_language_is_rejected() => RunTestAsync(async service =>
    {
        // Establish a Slovak original.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "sk"))], Path.GetTempPath());

        // Offer a Czech original of the same statement.
        var outcome = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.CS, "cs"))], Path.GetTempPath());

        // The second original is refused.
        Assert.Equal(
            DraftTextAction.SecondOriginal,
            outcome.Findings.TextResolutions.Single(text => text.DocumentType == DocumentType.Statement).Action);

        // And the problem keeps its one Slovak original.
        await QueryAsync(async context =>
        {
            var stored = await context.ProblemTexts.SingleAsync();
            Assert.Equal((Language.SK, "sk"), (stored.Language, stored.MarkdownText));
        });
    });

    /// <summary>
    /// A later draft can add a solution to a problem that was imported statement-only — the per-half upsert adds the
    /// solution row without disturbing the statement.
    /// </summary>
    [Fact]
    public Task A_solution_can_be_added_to_a_statement_only_problem() => RunTestAsync(async service =>
    {
        // Import the statement alone.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Re-import the same statement now carrying a solution.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement", "solution"))], Path.GetTempPath());

        // The solution is now present as the Slovak original.
        await QueryAsync(async context =>
        {
            var solution = await context.ProblemTexts.SingleAsync(text => text.DocumentType == DocumentType.Solution);
            Assert.True(solution.IsOriginal);
            Assert.Equal(Language.SK, solution.Language);
            Assert.Equal("solution", solution.MarkdownText);
        });
    });

    /// <summary>
    /// A draft carrying a populated tags list puts on each stored tag it names as one that came with the import,
    /// naming neither a person nor a run.
    /// </summary>
    [Fact]
    public Task A_populated_tags_list_assigns_the_tags() => RunTestAsync(async service =>
    {
        // Import a problem tagged with one Area slug and one Technique slug.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra", "am-gm-inequality"], Original(Language.SK, "s", "sol"))],
            Path.GetTempPath());

        // Read the stored tags back from the database.
        await QueryAsync(async context =>
        {
            // Both stored tags were joined to the problem.
            Assert.Equal(["algebra", "am-gm-inequality"], await TagSlugsAsync(context));

            // Each join row came with the import: no person or run behind it, and stamped when it was put on.
            var rows = await context.ProblemTags.ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.All(rows, row =>
            {
                Assert.Null(row.AddedByUserId);
                Assert.Null(row.AddedByRunId);
                Assert.NotNull(row.AddedAt);
            });
        });
    });

    /// <summary>
    /// A re-import that omits the <c>tags:</c> key (null) leaves the stored tags untouched — protecting tags assigned
    /// by an earlier draft from a tag-less re-import.
    /// </summary>
    [Fact]
    public Task Absent_tags_leave_existing_tags_untouched() => RunTestAsync(async service =>
    {
        // Import the problem tagged.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with no tags key at all.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, null, Original(Language.SK, "s"))], Path.GetTempPath());

        // Nothing moved — the absent key is not a clear — and the tag survives.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        await QueryAsync(async context => Assert.Equal(["algebra"], await TagSlugsAsync(context)));
    });

    /// <summary>
    /// A re-import with an explicit empty list clears the stored tags.
    /// </summary>
    [Fact]
    public Task An_empty_tags_list_clears_the_tags() => RunTestAsync(async service =>
    {
        // Import the problem tagged.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with an empty tags list.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, [], Original(Language.SK, "s"))], Path.GetTempPath());

        // The clear counts as an update and removes the join row.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(0, await context.ProblemTags.CountAsync()));
    });

    /// <summary>
    /// A re-import with a different tag set takes the imported tag it no longer lists off and puts the new one on.
    /// </summary>
    [Fact]
    public Task A_changed_tags_list_replaces_the_set() => RunTestAsync(async service =>
    {
        // Import with one tag.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import with a different one.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["number-theory"], Original(Language.SK, "s"))], Path.GetTempPath());

        // The set moved, leaving exactly the new tag.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(["number-theory"], await TagSlugsAsync(context)));
    });

    /// <summary>
    /// Re-importing the identical tag set changes nothing — the problem counts as unchanged, not updated.
    /// </summary>
    [Fact]
    public Task Re_importing_the_same_tags_changes_nothing() => RunTestAsync(async service =>
    {
        // Import tagged.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import the very same tags.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // The tag set matched, so the problem is unchanged and no rows were duplicated.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        await QueryAsync(async context => Assert.Equal(1, await context.ProblemTags.CountAsync()));
    });

    /// <summary>
    /// A re-import that only adds a tag, dropping none, is a change too: the problem counts as updated and holds both.
    /// </summary>
    [Fact]
    public Task Extending_the_tag_set_adds_the_new_tag() => RunTestAsync(async service =>
    {
        // Import with one tag.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import keeping it and adding another.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra", "number-theory"], Original(Language.SK, "s"))], Path.GetTempPath());

        // The set grew, so the problem is updated and holds both tags.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(["algebra", "number-theory"], await TagSlugsAsync(context)));
    });

    /// <summary>
    /// A re-import naming a stored tag in another spelling names the same tag, so the problem is unchanged.
    /// </summary>
    [Fact]
    public Task Re_importing_a_tag_in_another_spelling_changes_nothing() => RunTestAsync(async service =>
    {
        // Import tagged.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import the same tag, spelled with capitals and spaces around it.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, [" Algebra "], Original(Language.SK, "s"))], Path.GetTempPath());

        // The spelling folded onto the stored tag, so nothing moved and the one row stays.
        Assert.Equal(0, CountOf(second, ResolutionAction.Update));
        Assert.Equal(1, CountOf(second, ResolutionAction.Reuse));
        await QueryAsync(async context => Assert.Equal(["algebra"], await TagSlugsAsync(context)));
    });

    /// <summary>
    /// Reducing the tag set to a subset of itself — dropping one member while keeping another — is recognised as a
    /// change and leaves exactly the retained tag. This is the partial-overlap reconcile transition the disjoint
    /// replace and the full clear don't exercise.
    /// </summary>
    [Fact]
    public Task Reducing_the_tag_set_keeps_only_the_retained_tag() => RunTestAsync(async service =>
    {
        // Import with two tags.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra", "number-theory"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Re-import dropping one but keeping the other.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // The set moved, leaving exactly the retained tag.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));
        await QueryAsync(async context => Assert.Equal(["algebra"], await TagSlugsAsync(context)));
    });

    /// <summary>
    /// A re-import has its say only over the tags that came with an import. It puts on a slug no row holds and takes
    /// off an imported tag it no longer lists, while a run's tag, a person's tag and a removed tag stay as they are,
    /// listed or not. Re-applying the same draft then changes nothing, though the stored rows still differ from its
    /// list.
    /// </summary>
    [Fact]
    public Task A_re_import_changes_only_the_imported_tags() => RunTestAsync(async service =>
    {
        // Import a problem with every tag the test plays with, each of them imported.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [
                ProblemWithTags(
                    1, ["algebra", "number-theory", "combinatorics", "geometry", "graph-theory", "trigonometry"],
                    Original(Language.SK, "s"))
            ], Path.GetTempPath());

        // Hand two of the tags to other origins and take two off, as a run and a person would.
        await QueryAsync(async context =>
        {
            // A person, who puts one tag on and takes two off.
            var person = new User { Id = Guid.CreateVersion7(), ExternalId = "ext-tagger" };
            context.Users.Add(person);

            // A run, which puts one tag on.
            var run = new ModelRun
            {
                Output = ModelRunOutput.Tags,
                Model = "test-model",
                ReasoningEffort = null,
                Prompt = "Tag these problems.",
                FinishedAt = DateTimeOffset.UtcNow
            };
            context.ModelRuns.Add(run);

            // The problem's tags, by slug.
            var rows = await context.ProblemTags.Include(row => row.Tag).ToDictionaryAsync(row => row.Tag.Slug);

            // Number theory becomes the run's.
            rows["number-theory"].AddedByRunId = run.Id;

            // Combinatorics becomes the person's.
            rows["combinatorics"].AddedByUserId = person.Id;

            // And the person takes geometry and trigonometry off.
            foreach (var removed in new[] { rows["geometry"], rows["trigonometry"] })
            {
                // Each removal names the person.
                removed.RemovedAt = DateTimeOffset.UtcNow;
                removed.RemovedByUserId = person.Id;
            }

            // Save the new origins and the removals.
            await context.SaveChangesAsync();
        });

        // A draft keeping algebra, listing the removed geometry, adding functional equations, and leaving out the
        // rest, the removed trigonometry among them.
        DraftProblemContent[] draft =
            [ProblemWithTags(1, ["algebra", "geometry", "functional-equation"], Original(Language.SK, "s"))];

        // Re-import it.
        var second = await ImportOpenAsync(service, CsmoTarget(), RoundDate, draft, Path.GetTempPath());

        // The imported graph theory going and functional equations coming make an update.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));

        // Read the problem's rows back.
        await QueryAsync(async context =>
        {
            // Every row the problem holds: graph theory is gone outright, and both removals are still there.
            Assert.Equal(
                ["algebra", "combinatorics", "functional-equation", "geometry", "number-theory", "trigonometry"],
                await context.ProblemTags.Select(row => row.Tag.Slug).OrderBy(slug => slug).ToListAsync());

            // The tags on the problem: the draft's algebra and functional equations, and the run's and the person's,
            // which the draft can't take off.
            Assert.Equal(
                ["algebra", "combinatorics", "functional-equation", "number-theory"], await TagSlugsAsync(context));
        });

        // Re-import the very same draft.
        var third = await ImportOpenAsync(service, CsmoTarget(), RoundDate, draft, Path.GetTempPath());

        // Nothing changes, though the stored rows still differ from the draft's list.
        Assert.Equal(0, CountOf(third, ResolutionAction.Update));
    });

    /// <summary>
    /// A draft that lists the same slug twice (here with differing casing) collapses to a single tag row stored under
    /// the canonical slug, rather than tripping the (problem, tag) primary key on a duplicate insert.
    /// </summary>
    [Fact]
    public Task A_duplicate_or_case_variant_slug_collapses_to_one_canonical_row() => RunTestAsync(async service =>
    {
        // Import a problem whose tags list repeats one slug under two casings.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [ProblemWithTags(1, ["algebra", "Algebra"], Original(Language.SK, "s"))], Path.GetTempPath());

        // Exactly one row, stored under the canonical lowercase slug.
        await QueryAsync(async context =>
        {
            Assert.Equal(1, await context.ProblemTags.CountAsync());
            Assert.Equal(["algebra"], await TagSlugsAsync(context));
        });
    });

    /// <summary>
    /// Registering a competition in the middle of the registry array shifts the later competitions' positions; the
    /// import re-sequences the existing rows out of the way first, so the new competition lands without colliding with
    /// a stored sort order.
    /// </summary>
    [Fact]
    public Task Inserting_a_competition_mid_array_resequences_the_later_competitions() => RunTestAsync(async service =>
    {
        // Seed the competitions as they stood before "tst" entered the registry — csmo/memo/imo as a contiguous block.
        await QueryAsync(async context =>
        {
            // The pre-insertion rows, at the orders the registry then dictated.
            CompetitionTreeSeed.Root(context, "csmo", 1);
            CompetitionTreeSeed.Root(context, "memo", 2);
            CompetitionTreeSeed.Root(context, "imo", 3);

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a tst problem — tst sits at registry order 2, the slot memo currently holds.
        var result = await ImportOpenAsync(service,
            new DraftTarget("tst-d1", 2024, null), RoundDate,
            [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Every competition, the new one included, now carries its registry order.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // Check each competition in the final taxonomy.
            foreach (var slug in new[] { "csmo", "tst", "memo", "imo" })
            {
                // The stored row.
                var competition = await context.Competitions.SingleAsync(entity => entity.Slug == slug);

                // It sits at its registry position.
                Assert.Equal(metadata.Shared.SortOrder(slug), competition.SortOrder);
            }
        });

        // The renumbering is reported, memo and imo each shifted up by one.
        Assert.Contains(new SortOrderChange("memo", 2, 3), result.Findings.SortOrderChanges);
        Assert.Contains(new SortOrderChange("imo", 3, 4), result.Findings.SortOrderChanges);
    });

    /// <summary>
    /// A non-monotone drift — two competitions in swapped order — is reconciled by the park-then-renumber two-phase,
    /// which a naive in-place renumber couldn't do without transiently colliding on the unique sort-order index.
    /// </summary>
    [Fact]
    public Task A_swapped_pair_of_competitions_is_resequenced() => RunTestAsync(async service =>
    {
        // Seed csmo and memo with their orders swapped relative to the registry (registry puts them at 1 and 3).
        await QueryAsync(async context =>
        {
            // The swapped rows.
            CompetitionTreeSeed.Root(context, "csmo", 3);
            CompetitionTreeSeed.Root(context, "memo", 1);

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo problem, which renumbers the roots to the registry on its way down the draft's path.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Both rows now sit at their registry orders, the swap untangled.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // csmo dropped to its registry order.
            var csmo = await context.Competitions.SingleAsync(entity => entity.Slug == "csmo");
            Assert.Equal(metadata.Shared.SortOrder("csmo"), csmo.SortOrder);

            // memo rose to its registry order.
            var memo = await context.Competitions.SingleAsync(entity => entity.Slug == "memo");
            Assert.Equal(metadata.Shared.SortOrder("memo"), memo.SortOrder);
        });
    });

    /// <summary>
    /// Importing a draft into an empty database raises the whole chain of competitions its target names, each
    /// addressed by the path its slugs spell and positioned among its siblings.
    /// </summary>
    [Fact]
    public Task Importing_a_draft_raises_the_competition_chain() => RunTestAsync(async service =>
    {
        // Import a csmo-a-iii problem into a database carrying no taxonomy at all.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Every level the path names now stands as a competition.
        await QueryAsync(async context =>
        {
            // The whole tree, shallowest first.
            var tree = await context.Competitions.OrderBy(entity => entity.SortPath).ToListAsync();

            // One row per level, each extending the path above it.
            Assert.Equal(["csmo", "csmo-a", "csmo-a-iii"], tree.Select(entity => entity.Path));

            // The brand heads the tree, so nothing sits above it.
            Assert.Null(tree[0].ParentId);

            // Each level below hangs off the one before it.
            Assert.Equal(tree[0].Id, tree[1].ParentId);
            Assert.Equal(tree[1].Id, tree[2].ParentId);

            // The sort path reads down the chain: csmo first among the brands, a first among its categories,
            // iii fourth among its rounds. A root extends nothing, so it carries its own position alone.
            Assert.Equal(["0001", "0001.0001", "0001.0001.0004"], tree.Select(entity => entity.SortPath));

            // The round hangs off the deepest level, which is where its problems sit in the tree.
            var round = await context.Rounds
                .Include(entity => entity.Competition)
                .SingleAsync();
            Assert.Equal("csmo-a-iii", round.Competition.Path);
        });
    });

    /// <summary>
    /// A single-segment competition path stops the chain at the root, so a whole brand running as one sitting is
    /// what its problems hang under.
    /// </summary>
    [Fact]
    public Task A_root_path_stands_for_the_whole_competition() => RunTestAsync(async service =>
    {
        // Import an imo problem, imo being a competition the registry gives no rounds at all.
        await ImportOpenAsync(service,
            new DraftTarget("imo", 2024, null), RoundDate,
            [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // The brand is the only row, and the round hangs off it.
        await QueryAsync(async context =>
        {
            // The whole tree.
            var tree = await context.Competitions.ToListAsync();

            // Nothing sits below the brand, since the flat sitting is the brand itself.
            Assert.Equal(["imo"], tree.Select(entity => entity.Path));

            // The round resolves to that brand, with no node of its own in between.
            var round = await context.Rounds
                .Include(entity => entity.Competition)
                .SingleAsync();
            Assert.Equal("imo", round.Competition.Path);
        });
    });

    /// <summary>
    /// A competition holds its absolute registry position rather than being packed against its siblings, so
    /// one joining ahead of another slots in without disturbing it and the rounds a category never ran leave
    /// their slots empty.
    /// </summary>
    [Fact]
    public Task A_competition_holds_its_absolute_registry_position() => RunTestAsync(async service =>
    {
        // Import csmo-a-iii first, which leaves it the only round under its category.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Then import csmo-a-i, which the registry orders ahead of iii.
        await ImportOpenAsync(service,
            new DraftTarget("csmo-a-i", 2024, null), RoundDate,
            [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Both sit where csmo's round list puts them, the unused s and ii slots left open between them.
        await QueryAsync(async context =>
        {
            // The category's children, in the order they sort.
            var rounds = await context.Competitions
                .Where(entity => entity.Parent!.Path == "csmo-a")
                .OrderBy(entity => entity.SortOrder)
                .ToListAsync();

            // The newcomer took the front, and iii kept the position it already held.
            Assert.Equal(["csmo-a-i", "csmo-a-iii"], rounds.Select(entity => entity.Path));
            Assert.Equal([1, 4], rounds.Select(entity => entity.SortOrder));

            // The sort paths carry the same positions, and are what the tree is read in order by.
            Assert.Equal(["0001.0001.0001", "0001.0001.0004"], rounds.Select(entity => entity.SortPath));
        });
    });

    /// <summary>
    /// Re-sequencing reaches every generation the chain descends through, not just the roots: a round shifted up
    /// in the registry is renumbered on import.
    /// </summary>
    [Fact]
    public Task Inserting_a_round_mid_array_resequences_the_sibling_rounds() => RunTestAsync(async service =>
    {
        // Seed csmo-a with two rounds as they stood before "s"/"ii" entered — i and iii as a contiguous block.
        await QueryAsync(async context =>
        {
            // Chain places each round at the next free slot, so they land contiguously at 1 and 2.
            CompetitionTreeSeed.Chain(context, "csmo-a-i");
            CompetitionTreeSeed.Chain(context, "csmo-a-iii");

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo-a-iii problem — the import reconciles the generation before reusing the node.
        var result = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Round iii now carries its registry order, shifted up from the stored 2.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // The stored node.
            var roundIii = await context.Competitions.SingleAsync(entity => entity.Path == "csmo-a-iii");

            // It sits at its registry position among its siblings.
            Assert.Equal(metadata.Shared.SortOrder("csmo-a-iii"), roundIii.SortOrder);
        });

        // The renumbering is reported.
        Assert.Contains(new SortOrderChange("csmo-a-iii", 2, 4), result.Findings.SortOrderChanges);
    });

    /// <summary>
    /// Re-sequencing reaches the middle generation too: a category shifted up in the registry is renumbered on
    /// the import, and the sort paths below it are rewritten to match.
    /// </summary>
    [Fact]
    public Task Inserting_a_category_mid_array_resequences_the_later_categories() => RunTestAsync(async service =>
    {
        // Seed csmo's categories a and c as they stood before "b" entered — a contiguous a/c block.
        await QueryAsync(async context =>
        {
            // Chain places each category at the next free slot under csmo, so they land at 1 and 2.
            CompetitionTreeSeed.Chain(context, "csmo-a");
            CompetitionTreeSeed.Chain(context, "csmo-c");

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo-a-iii problem — the import reconciles csmo's children before reusing category a.
        var result = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Category c now carries its registry order, shifted up from the stored 2.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // The stored node.
            var categoryC = await context.Competitions.SingleAsync(entity => entity.Path == "csmo-c");

            // It sits at its registry position.
            Assert.Equal(metadata.Shared.SortOrder("csmo-c"), categoryC.SortOrder);
        });

        // The renumbering is reported.
        Assert.Contains(new SortOrderChange("csmo-c", 2, 3), result.Findings.SortOrderChanges);
    });

    /// <summary>
    /// Importing onto a DB that already agrees with the registry renumbers nothing.
    /// </summary>
    [Fact]
    public Task A_registry_consistent_db_is_not_resequenced() => RunTestAsync(async service =>
    {
        // Seed a competition already at its registry order.
        await QueryAsync(async context =>
        {
            // The registry-consistent row.
            CompetitionTreeSeed.Root(context, "csmo", 1);

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo problem onto the consistent DB.
        var result = await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Nothing drifted, so nothing was re-sequenced.
        Assert.Empty(result.Findings.SortOrderChanges);
    });

    /// <summary>
    /// A generation that both drifted out of order and gained siblings above it: the two stored rounds swap
    /// relative to each other while moving into slots the registry only grew later, so their targets sit above
    /// every order the generation currently holds. Parking has to clear the highest target, not just the highest
    /// stored order, or one mover lands on the slot another is still parked in.
    /// </summary>
    [Fact]
    public Task A_swapped_pair_moving_into_new_slots_is_resequenced() => RunTestAsync(async service =>
    {
        // Seed csmo-a with iii and ii inverted, as a two-round block from before "i" and "s" entered the registry.
        await QueryAsync(async context =>
        {
            // Chain places each round at the next free slot, so iii lands at 1 and ii at 2.
            CompetitionTreeSeed.Chain(context, "csmo-a-iii");
            CompetitionTreeSeed.Chain(context, "csmo-a-ii");

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo-a-iii problem — the import reconciles the generation before reusing the node.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Both rounds now sit at their registry orders, the inversion untangled.
        await QueryAsync<IMetadataLocalizationService>(async (context, metadata) =>
        {
            // Each stored round in turn.
            foreach (var path in new[] { "csmo-a-ii", "csmo-a-iii" })
            {
                // The stored node.
                var node = await context.Competitions.SingleAsync(entity => entity.Path == path);

                // It sits at its registry position among its siblings.
                Assert.Equal(metadata.Shared.SortOrder(path), node.SortOrder);
            }
        });
    });

    /// <summary>
    /// A sort path reads down the whole chain, so renumbering a node has to restamp everything below it — not
    /// just the node that moved. The tree is read in order by those paths, so a descendant left holding its old
    /// one would sort against a position its ancestor no longer occupies.
    /// </summary>
    [Fact]
    public Task Resequencing_a_node_restamps_the_sort_paths_below_it() => RunTestAsync(async service =>
    {
        // Seed csmo's categories a and c as a contiguous block from before "b" entered, c carrying a round of its own.
        await QueryAsync(async context =>
        {
            // Chain places category a at 1 and its round iii at 1 below it.
            CompetitionTreeSeed.Chain(context, "csmo-a-iii");

            // Category c follows at 2, its round i landing at 1 below it.
            CompetitionTreeSeed.Chain(context, "csmo-c-i");

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // Import a csmo-a-iii problem — the import reconciles csmo's children, which shifts category c up.
        await ImportOpenAsync(service,
            CsmoTarget(), RoundDate, [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath());

        // Both moved nodes and their descendants carry paths built from the new positions.
        await QueryAsync(async context =>
        {
            // Category c moved from 2 to its registry order 3, and its round rode along.
            var categoryRound = await context.Competitions.SingleAsync(entity => entity.Path == "csmo-c-i");
            Assert.Equal("0001.0003.0001", categoryRound.SortPath);

            // Round iii moved from 1 to its registry order 4 under a category that stayed put.
            var nationalRound = await context.Competitions.SingleAsync(entity => entity.Path == "csmo-a-iii");
            Assert.Equal("0001.0001.0004", nationalRound.SortPath);
        });
    });

    /// <summary>
    /// A node the registry can't place has no position to give it, so the import throws rather than writing a row
    /// whose sort order is invented.
    /// </summary>
    [Fact]
    public Task A_draft_naming_an_unregistered_competition_throws() => RunTestAsync(async service =>
    {
        // Import a draft whose competition the registry doesn't carry.
        await Assert.ThrowsAsync<InvalidOperationException>(() => ImportOpenAsync(service,
            new DraftTarget("notacomp-i", 2024, null), RoundDate,
            [Problem(1, Original(Language.SK, "statement"))], Path.GetTempPath()));

        // Nothing was written on the way to the throw.
        await QueryAsync(async context => Assert.Empty(await context.Competitions.ToListAsync()));
    });

    /// <summary>
    /// A dry run reports what the real import of the same draft then does, and keeps nothing: no renumbering, no row,
    /// no upload. The draft renumbers two generations, updates a problem, creates one and carries a figure, so each
    /// part of the report has something to agree on.
    /// </summary>
    [Fact]
    public Task A_dry_run_reports_what_the_import_then_does_and_keeps_nothing() => RunTestAsync(async service =>
    {
        // Seed drift at two different depths, memo a slot early among the roots and iii three slots early among its
        // category's rounds, plus a 2024 round of iii already holding problem 1.
        await QueryAsync(async context =>
        {
            // csmo takes the first root slot, iii the first round slot under category a.
            var nationalRound = CompetitionTreeSeed.Chain(context, "csmo-a-iii");

            // memo follows csmo at the second root slot, where the registry now puts tst.
            CompetitionTreeSeed.Root(context, "memo", 2);

            // The 2024 season.
            var season = new Season { Id = Guid.NewGuid(), StartYear = 2024, EditionNumber = 74 };
            context.Seasons.Add(season);

            // The season's sitting of csmo-a-iii.
            var round = new Round
            {
                Id = Guid.NewGuid(),
                CompetitionId = nationalRound.Id,
                SeasonId = season.Id,
                Date = RoundDate
            };
            context.Rounds.Add(round);

            // Problem 1 in the round.
            var problem = new Problem { Id = Guid.NewGuid(), RoundId = round.Id, Number = 1, Slug = ProblemSlug };
            context.Problems.Add(problem);

            // Problem 1's Slovak original statement.
            context.ProblemTexts.Add(new ProblemText
            {
                ProblemId = problem.Id,
                DocumentType = DocumentType.Statement,
                Language = Language.SK,
                IsOriginal = true,
                MarkdownText = "statement",
                DateModified = DateTime.UtcNow
            });

            // Persist the seed.
            await context.SaveChangesAsync();
        });

        // A draft folder holding the figure the new problem references.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-dry-run-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "fig.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // Problem 1 corrected, and a new problem 2 carrying the figure.
        DraftProblemContent[] problems =
        [
            Problem(1, Original(Language.SK, "corrected")),
            new(2, HasSidecar: true, ["Jaromír Šimša"], SolutionLink: null, Tags: null, Proposal: null,
                [Original(Language.SK, "see ![f](images/fig.svg)")], Images: ["fig.svg"])
        ];

        // The dry run.
        var dryRun = Assert.IsType<DraftImportFinished>(await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, VisibleSince: null, SolutionsVisibleSince: null), problems, folder,
            dryRun: true));

        // The dry run has something to report in every part the comparison below reads.
        Assert.NotEmpty(dryRun.Findings.SortOrderChanges);
        Assert.Equal(
            [ResolutionAction.Update, ResolutionAction.Create],
            dryRun.Findings.Problems.Select(problem => problem.Action));
        Assert.NotEmpty(dryRun.Findings.TextResolutions);

        // Nothing the dry run reported was kept: the drift is still there, problem 1 reads as it did, and problem 2
        // never landed.
        await QueryAsync(async context =>
        {
            Assert.Equal(2, (await context.Competitions.SingleAsync(node => node.Path == "memo")).SortOrder);
            Assert.Equal("statement", (await context.ProblemTexts.SingleAsync()).MarkdownText);
            Assert.Equal(1, await context.Problems.CountAsync());
        });

        // And no figure went up.
        Assert.Empty(_uploader.Uploads);

        // The real import of the same draft.
        var imported = Assert.IsType<DraftImportFinished>(await service.ImportAsync(
            CsmoTarget(), new DraftRound(RoundDate, VisibleSince: null, SolutionsVisibleSince: null), problems, folder,
            dryRun: false));

        // The two agree, part by part.
        Assert.Equal([.. dryRun.Findings.Entities], imported.Findings.Entities.ToList());
        Assert.Equal([.. dryRun.Findings.SortOrderChanges], imported.Findings.SortOrderChanges.ToList());
        Assert.Equal(
            [.. dryRun.Findings.Problems.Select(Describe)], imported.Findings.Problems.Select(Describe).ToList());
        Assert.Equal([.. dryRun.Findings.TextResolutions], imported.Findings.TextResolutions.ToList());

        // Only the real import pushed the figure.
        Assert.Null(dryRun.Uploads);
        Assert.Equal(new ImageUploads(1, 0), imported.Uploads);
    });

    /// <summary>
    /// A draft the database refuses comes back with every refusal at once, and nothing of it is kept: not the
    /// problem before the refused one, not its figure, and not what a later problem flushes to the database before
    /// the refusal is known.
    /// </summary>
    [Fact]
    public Task A_refused_import_reports_every_refusal_and_keeps_nothing() => RunTestAsync(async service =>
    {
        // Problems 1 and 2, with Slovak originals.
        await ImportOpenAsync(service, CsmoTarget(), RoundDate,
            [Problem(1, Original(Language.SK, "one")), Problem(2, Original(Language.SK, "two"))], Path.GetTempPath());

        // A draft folder holding the figure the new problem references.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-refused-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "fig.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // A clean new problem 3 carrying the figure, a Czech original of problem 2, problem 1 crediting another
        // author, whose replaced credits are flushed on the spot, and a problem 5 leaving a gap.
        var outcome = await ImportOpenAsync(service, CsmoTarget(), RoundDate,
        [
            new(3, HasSidecar: true, ["Jaromír Šimša"], SolutionLink: null, Tags: null, Proposal: null,
                [Original(Language.SK, "see ![f](images/fig.svg)")], Images: ["fig.svg"]),
            Problem(2, Original(Language.CS, "dva")),
            ProblemBy(1, ["Alice"], Original(Language.SK, "one")),
            Problem(5, Original(Language.SK, "five"))
        ], folder);

        // Both refusals come back.
        Assert.Contains(outcome.Findings.TextResolutions, text => text.Action == DraftTextAction.SecondOriginal);
        Assert.Equal([4], outcome.Findings.MissingProblemOrders.ToList());

        // The round holds what it did, problem 1 still credits its first author, and problem 2 one original.
        await QueryAsync(async context =>
        {
            Assert.Equal([1, 2], await context.Problems
                .Select(problem => problem.Number)
                .OrderBy(number => number)
                .ToListAsync());
            Assert.Equal(["Jaromír Šimša"], await context.ProblemAuthors
                .Where(problemAuthor => problemAuthor.Problem.Slug == ProblemSlug)
                .Select(problemAuthor => problemAuthor.Author.Name)
                .ToListAsync());
            Assert.Equal(2, await context.ProblemTexts.CountAsync());
        });

        // And no figure went up.
        Assert.Empty(_uploader.Uploads);
    });

    /// <summary>
    /// A pick naming a number another pick holds is refused even when a later problem flushes to the database before
    /// the refusal is known, and nothing of the draft is kept: the refused pick goes in without its filing, so the
    /// flush doesn't trip over the number either.
    /// </summary>
    [Fact]
    public Task A_refused_filing_keeps_nothing_through_a_flush() => RunTestAsync(async service =>
    {
        // #14 at place 8, with no authors.
        await ImportPoolAsync(service, Pick(8, new DraftProposal(14, "Chameleons", ProposalArea.Combinatorics, [])));

        // A new pick at place 9 naming #14 too, then #14 again crediting an author, whose credits flush on the spot.
        var outcome = await ImportPoolAsync(service,
            Pick(9, new DraftProposal(14, "Lattice", ProposalArea.Geometry, [])),
            Pick(8, new DraftProposal(14, "Chameleons", ProposalArea.Combinatorics, [])) with { Authors = ["Alice"] });

        // The number is refused, naming the pick that holds it.
        Assert.Equal(
            new ProposalNumberTaken("76-mathcomps-proposals-9", 14, "76-mathcomps-proposals-8"),
            Assert.Single(outcome.Findings.ProposalConflicts));

        // The pool holds what it did: one problem, one proposal, and nobody credited.
        await QueryAsync(async context =>
        {
            Assert.Equal(1, await context.Problems.CountAsync());
            Assert.Equal(1, await context.Proposals.CountAsync());
            Assert.Equal(0, await context.ProblemAuthors.CountAsync());
        });
    });

    /// <summary>
    /// An upload that fails takes the import down with it. The figure never reached storage, so nothing that would
    /// point at it is kept, the taxonomy raised on the way included.
    /// </summary>
    [Fact]
    public Task A_failed_upload_keeps_nothing() => RunTestAsync(async service =>
    {
        // A draft folder holding the figure the problem references.
        var folder = Path.Combine(Path.GetTempPath(), $"bulkimport-unreachable-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(folder, "images"));
        await File.WriteAllTextAsync(
            Path.Combine(folder, "images", "fig.svg"), "<svg width=\"100px\" height=\"80px\"></svg>");

        // A problem carrying the figure.
        var problem = new DraftProblemContent(
            1, true, ["Author"], null, null, Proposal: null, [Original(Language.SK, "see ![f](images/fig.svg)")],
            ["fig.svg"]);

        // Importing the problem fails at the upload.
        await Assert.ThrowsAsync<IOException>(() =>
            ImportOpenAsync(service, CsmoTarget(), RoundDate, [problem], folder));

        // Neither the problem nor its competition was kept.
        var kept = await QueryValueAsync(async context =>
            (await context.Problems.CountAsync(), await context.Competitions.CountAsync()));
        Assert.Equal((0, 0), kept);
    }, overrides: services => services.AddSingleton<ITrackedFileUploader>(_ => new TrackedFileUploader(
        new UnreachableStorage(), Create(new UploadLedgerOptions { LedgerDirectory = _ledgerDirectory }))));

    /// <summary>
    /// A pick written in English alone goes into the pool. Its problem lands with the English text as the original.
    /// Its proposal is filed under the block's number, title, area and categories, live and not set aside.
    /// </summary>
    [Fact]
    public Task An_english_only_pick_enters_the_pool_with_its_proposal() => RunTestAsync(async service =>
    {
        // #14 at place 8, recommended for advanced and elementary.
        var pick = Pick(8, new DraftProposal(14, "Chameleons", ProposalArea.Combinatorics, ["advanced", "elementary"]));

        // Import it.
        await ImportPoolAsync(service, pick);

        // Read back what landed.
        await QueryAsync(async context =>
        {
            // The problem sits at its place.
            var problem = await context.Problems.SingleAsync();
            Assert.Equal("76-mathcomps-proposals-8", problem.Slug);

            // Its statement and solution are both English, both the original.
            var texts = await context.ProblemTexts.Where(text => text.ProblemId == problem.Id).ToListAsync();
            Assert.Equal(2, texts.Count);
            Assert.All(texts, text => Assert.Equal((Language.EN, true), (text.Language, text.IsOriginal)));

            // The proposal filing it carries the block.
            var proposal = await context.Proposals.SingleAsync();
            Assert.Equal(problem.Id, proposal.ProblemId);
            Assert.Equal(14, proposal.Number);
            Assert.Equal("Chameleons", proposal.Title);
            Assert.Equal(ProposalArea.Combinatorics, proposal.Area);
            Assert.Equal(["elementary", "advanced"], await RecommendedAsync(context));

            // It enters the pool live, for every reviewer to see.
            Assert.False(proposal.IsSetAside);
            Assert.Null(proposal.DeletedAt);
        });
    });

    /// <summary>
    /// A pick enters the pool of the organization its draft names, which is what keeps the olympiad's proposals out of
    /// MathComps' selection. It is recommended for that organization's category of the name its block gives, never
    /// for MathComps' category of the same name.
    /// </summary>
    [Fact]
    public Task A_pick_enters_the_pool_its_draft_names() => RunTestAsync(async service =>
    {
        // The olympiad's id, once seeded
        var olympiadId = Guid.Empty;

        // The olympiad, beside MathComps, listing a category named like one of MathComps'
        await QueryAsync(async context =>
        {
            // The olympiad's row and its category
            olympiadId = SelectionSeed.NewOrganization(context, "olympiad", "elementary");

            // Persist the seed
            await context.SaveChangesAsync();
        });

        // #1 at place 8, recommended for elementary, through a draft for the olympiad's pool
        await service.ImportAsync(
            new DraftTarget(HostedTaxonomy.ProposalsPath, 2026, "olympiad"),
            new DraftRound(
                new DateOnly(2026, 9, 14), HostedTaxonomy.ProposalsVisibleSince, SolutionsVisibleSince: null),
            [Pick(8, new DraftProposal(1, "Chameleons", ProposalArea.Combinatorics, ["elementary"]))],
            Path.GetTempPath(), dryRun: false);

        // The organization the proposal is filed under
        var organizationId = await QueryValueAsync(context =>
            context.Proposals.Select(proposal => proposal.OrganizationId).SingleAsync());

        // The organizations of the categories the proposal is recommended for
        var categoryOrganizationIds = await QueryValueAsync(context => context.ProposalRecommendations
            .Select(recommendation => recommendation.Category.OrganizationId)
            .ToListAsync());

        // Both belong to the olympiad
        Assert.Equal(olympiadId, organizationId);
        Assert.Equal([olympiadId], categoryOrganizationIds);
    });

    /// <summary>
    /// A re-import refreshes the proposal's title, area and categories from the draft, and leaves the reviewers'
    /// set-aside mark as it is.
    /// </summary>
    [Fact]
    public Task A_reimport_refreshes_the_title_area_and_categories() => RunTestAsync(async service =>
    {
        // Import #14 at place 8, recommended for the elementary paper.
        await ImportPoolAsync(service, Pick(8, new DraftProposal(
            14, "Chameleons", ProposalArea.Combinatorics, ["elementary"])));

        // The reviewers set it aside.
        await QueryAsync(async context =>
        {
            // The pick's proposal, set aside.
            (await context.Proposals.SingleAsync()).IsSetAside = true;

            // Persist their change.
            await context.SaveChangesAsync();
        });

        // Re-import it under a new title and area, recommended for advanced and intermediate.
        var second = await ImportPoolAsync(service, Pick(8, new DraftProposal(
            14, "Chameleons on the island", ProposalArea.Algebra, ["advanced", "intermediate"])));

        // The proposal moved, so the problem counts as updated.
        Assert.Equal(1, CountOf(second, ResolutionAction.Update));

        // Read back the proposal.
        await QueryAsync(async context =>
        {
            // The title, the area and the categories are the draft's, elementary gone.
            var proposal = await context.Proposals.SingleAsync();
            Assert.Equal("Chameleons on the island", proposal.Title);
            Assert.Equal(ProposalArea.Algebra, proposal.Area);
            Assert.Equal(["intermediate", "advanced"], await RecommendedAsync(context));

            // The set-aside mark is still the reviewers'.
            Assert.True(proposal.IsSetAside);
        });
    });

    /// <summary>
    /// A re-import naming the stored categories in either order leaves the proposal as it is. A proposal's categories
    /// are a set, so comparing them in order would rewrite a proposal of several categories on every re-import.
    /// </summary>
    [Fact]
    public Task A_reimport_naming_the_categories_in_any_order_changes_nothing() => RunTestAsync(async service =>
    {
        // Import #14 at place 8, recommended for advanced and elementary.
        await ImportPoolAsync(service, Pick(8, new DraftProposal(
            14, "Chameleons", ProposalArea.Combinatorics, ["advanced", "elementary"])));

        // Re-import it naming the two in the same order.
        var sameOrder = await ImportPoolAsync(service, Pick(8, new DraftProposal(
            14, "Chameleons", ProposalArea.Combinatorics, ["advanced", "elementary"])));

        // Re-import it naming them the other way round.
        var otherOrder = await ImportPoolAsync(service, Pick(8, new DraftProposal(
            14, "Chameleons", ProposalArea.Combinatorics, ["elementary", "advanced"])));

        // Both leave the problem unchanged.
        Assert.Equal(
            (1, 1), (CountOf(sameOrder, ResolutionAction.Reuse), CountOf(otherOrder, ResolutionAction.Reuse)));
    });

    /// <summary>
    /// A moved proposal counts its problem as updated: a pick filed exactly as its block says is unchanged, one
    /// recommended for other categories is updated, and a new one is inserted.
    /// </summary>
    [Fact]
    public Task A_moved_proposal_counts_its_problem_as_updated() => RunTestAsync(async service =>
    {
        // #14 and #15, both recommended for elementary.
        await ImportPoolAsync(service,
            Pick(8, new DraftProposal(14, "Chameleons", ProposalArea.Combinatorics, ["elementary"])),
            Pick(9, new DraftProposal(15, "Lattice", ProposalArea.Geometry, ["elementary"])));

        // #14 as it stands, #15 recommended for advanced instead, and a new #16.
        var outcome = await ImportPoolAsync(service,
            Pick(8, new DraftProposal(14, "Chameleons", ProposalArea.Combinatorics, ["elementary"])),
            Pick(9, new DraftProposal(15, "Lattice", ProposalArea.Geometry, ["advanced"])),
            Pick(10, new DraftProposal(16, "Coins", ProposalArea.NumberTheory, [])));

        // #14 is left as it was, #15 is updated, and #16 is created.
        Assert.Equal(
            [ResolutionAction.Reuse, ResolutionAction.Update, ResolutionAction.Create],
            outcome.Findings.Problems.Select(problem => problem.Action).ToList());
    });

    /// <summary>
    /// Puts the one round the test has imported into a hosted group announcing the given number of problems, the
    /// way a group declaration does, with the group closing at the instant that round is already embargoed to.
    /// </summary>
    /// <param name="closesAt">When the group closes, which is also the embargo its round carries.</param>
    /// <param name="problemCount">The number of problems the group announces.</param>
    /// <returns>A task representing the seeding.</returns>
    private Task HostTheRoundAsync(DateTimeOffset closesAt, int problemCount) => QueryAsync(async context =>
    {
        // The group on the terms it runs.
        var group = new HostedGroup
        {
            Slug = "mc-2026-1",
            OpensAt = closesAt.AddDays(-14),
            ClosesAt = closesAt,
            ClockMinutes = 120,
            AllowsReentry = false,
            ProblemCount = problemCount,
        };
        context.HostedGroups.Add(group);

        // The round it now runs.
        (await context.Rounds.SingleAsync()).HostedGroup = group;

        // Submit changes.
        await context.SaveChangesAsync();
    });

    /// <summary>
    /// Reads the author names credited on the single test problem, in ordinal order.
    /// </summary>
    /// <param name="context">The query context.</param>
    /// <returns>The author names, ordered by their ordinal.</returns>
    private static async Task<List<string>> AuthorNamesAsync(MathCompsDbContext context) =>
        await context.ProblemAuthors
            .OrderBy(problemAuthor => problemAuthor.Ordinal)
            .Join(context.Authors, problemAuthor => problemAuthor.AuthorId, author => author.Id,
                (_, author) => author.Name)
            .ToListAsync();

    /// <summary>
    /// Reads the slugs currently tagged on the single test problem, the removed tags left out, in alphabetical order.
    /// </summary>
    /// <param name="context">The query context.</param>
    /// <returns>The tagged slugs.</returns>
    private static async Task<List<string>> TagSlugsAsync(MathCompsDbContext context) =>
        await context.ProblemTags
            .Where(ProblemTag.IsCurrent)
            .Join(context.Tags, problemTag => problemTag.TagId, tag => tag.Id, (_, tag) => tag.Slug)
            .OrderBy(slug => slug)
            .ToListAsync();

    /// <summary>
    /// The round date every draft in these tests imports under.
    /// </summary>
    private static DateOnly RoundDate => new(2024, 3, 15);

    /// <summary>
    /// Builds the draft target for the csmo-a-iii · 2024 round.
    /// </summary>
    /// <returns>The configured target.</returns>
    private static DraftTarget CsmoTarget() => new("csmo-a-iii", 2024, null);

    /// <summary>
    /// Imports a draft whose round is open to readers and shows its solutions, which is what every test that isn't
    /// about either instant wants. The ones that are call the service directly, so the instant they care about is
    /// visible at the call.
    /// </summary>
    /// <param name="service">The service under test.</param>
    /// <param name="target"><inheritdoc cref="IDraftImportService.ImportAsync" path="/param[@name='target']"/></param>
    /// <param name="date"><inheritdoc cref="Round.Date" path="/summary"/></param>
    /// <param name="problems">
    /// <inheritdoc cref="IDraftImportService.ImportAsync" path="/param[@name='problems']"/>
    /// </param>
    /// <param name="draftFolder">
    /// <inheritdoc cref="IDraftImportService.ImportAsync" path="/param[@name='draftFolder']"/>
    /// </param>
    /// <returns><inheritdoc cref="IDraftImportService.ImportAsync" path="/returns"/></returns>
    private static async Task<DraftImportFinished> ImportOpenAsync(
        IDraftImportService service,
        DraftTarget target,
        DateOnly date,
        IReadOnlyList<DraftProblemContent> problems,
        string draftFolder) =>
        // The import, which went through the whole draft
        Assert.IsType<DraftImportFinished>(
            await service.ImportAsync(
                target, new DraftRound(date, VisibleSince: null, SolutionsVisibleSince: null), problems, draftFolder,
                dryRun: false));

    /// <summary>
    /// Imports a draft for the 2026 round of MathComps' pool, under
    /// <see cref="HostedTaxonomy.ProposalsVisibleSince"/>.
    /// </summary>
    /// <param name="service">The service under test.</param>
    /// <param name="problems">
    /// <inheritdoc cref="IDraftImportService.ImportAsync" path="/param[@name='problems']"/>
    /// </param>
    /// <returns><inheritdoc cref="IDraftImportService.ImportAsync" path="/returns"/></returns>
    private static async Task<DraftImportFinished> ImportPoolAsync(
        IDraftImportService service, params DraftProblemContent[] problems) =>
        // The import, which went through the whole draft
        Assert.IsType<DraftImportFinished>(await service.ImportAsync(
            new DraftTarget(HostedTaxonomy.ProposalsPath, 2026, Organization.MathCompsSlug),
            new DraftRound(
                new DateOnly(2026, 9, 14), HostedTaxonomy.ProposalsVisibleSince, SolutionsVisibleSince: null),
            problems, Path.GetTempPath(), dryRun: false));

    /// <summary>
    /// How many of an import's problems it treated the given way.
    /// </summary>
    /// <param name="outcome">What the import did.</param>
    /// <param name="action">What the import did to the problems counted.</param>
    /// <returns>The count.</returns>
    private static int CountOf(DraftImportFinished outcome, ResolutionAction action) =>
        // The import's problems treated that way
        outcome.Findings.Problems.Count(problem => problem.Action == action);

    /// <summary>
    /// A problem's outcome as one string, so two compare by value with their languages included, which the record's
    /// own equality compares by reference.
    /// </summary>
    /// <param name="problem">The problem's outcome.</param>
    /// <returns>The problem's slug, action and languages, joined into one string.</returns>
    private static string Describe(ProblemResolution problem) =>
        // The slug, the action and the languages in draft order
        $"{problem.Slug} {problem.Action} {string.Join(",", problem.Languages)}";

    /// <summary>
    /// Builds a pick: a problem written in English alone, with a statement and a solution.
    /// </summary>
    /// <param name="order">The pick's place.</param>
    /// <param name="proposal">The <c>proposal:</c> block the pick's <c>pN.yaml</c> carries.</param>
    /// <returns>The configured problem content.</returns>
    private static DraftProblemContent Pick(int order, DraftProposal proposal) =>
        new(order, HasSidecar: true, Authors: [], SolutionLink: null, Tags: null, proposal,
            Texts: [Original(Language.EN, "statement", "solution")], Images: []);

    /// <summary>
    /// Reads the categories the one proposal imported is recommended for.
    /// </summary>
    /// <param name="context">The reading context.</param>
    /// <returns>The categories' names, in the order the categories run.</returns>
    private static Task<List<string>> RecommendedAsync(MathCompsDbContext context) =>
        // Every recommendation there is, the test having imported one proposal
        context.ProposalRecommendations
            .OrderBy(recommendation => recommendation.Category.Position)
            .Select(recommendation => recommendation.Category.Name)
            .ToListAsync();

    /// <summary>
    /// Builds a draft problem with a single author and no images.
    /// </summary>
    /// <param name="order">The problem's 1-based order.</param>
    /// <param name="texts">The problem's text variants.</param>
    /// <returns>The configured problem content.</returns>
    private static DraftProblemContent Problem(int order, params DraftTextContent[] texts) =>
        ProblemBy(order, ["Jaromír Šimša"], texts);

    /// <summary>
    /// Builds a draft problem with the given authors and no images.
    /// </summary>
    /// <param name="order">The problem's 1-based order.</param>
    /// <param name="authors">The author names in order, or null for no <c>authors:</c> key.</param>
    /// <param name="texts">The problem's text variants.</param>
    /// <returns>The configured problem content.</returns>
    private static DraftProblemContent ProblemBy(
        int order, ImmutableArray<string>? authors, params DraftTextContent[] texts) =>
        new(order, HasSidecar: true, authors, SolutionLink: null, Tags: null, Proposal: null,
            Texts: [.. texts], Images: []);

    /// <summary>
    /// Builds a draft problem carrying the given tags and a single author.
    /// </summary>
    /// <param name="order">The problem's 1-based order.</param>
    /// <param name="tags">The tag slugs, or null for no <c>tags:</c> key.</param>
    /// <param name="texts">The problem's text variants.</param>
    /// <returns>The configured problem content.</returns>
    private static DraftProblemContent ProblemWithTags(
        int order, ImmutableArray<string>? tags, params DraftTextContent[] texts) =>
        new(order, HasSidecar: true, ["Jaromír Šimša"], SolutionLink: null, Tags: tags, Proposal: null,
            Texts: [.. texts], Images: []);

    /// <summary>
    /// Builds an original text variant.
    /// </summary>
    /// <param name="language">The original's language.</param>
    /// <param name="statement">The statement markdown.</param>
    /// <param name="solution">The solution markdown, or null when absent.</param>
    /// <param name="hints">The author's hints, weakest nudge first.</param>
    /// <returns>The original text content.</returns>
    private static DraftTextContent Original(
        Language language, string statement, string? solution = null, params string[] hints) =>
        new(language, Original: true, statement, solution, [.. hints], GradingNote: null);

    /// <summary>
    /// Builds a translation text variant.
    /// </summary>
    /// <param name="language">The translation's language.</param>
    /// <param name="statement">The statement markdown.</param>
    /// <param name="solution">The solution markdown, or null when absent.</param>
    /// <returns>The translation text content.</returns>
    private static DraftTextContent Translation(Language language, string statement, string? solution = null) =>
        new(language, Original: false, statement, solution, Hints: [], GradingNote: null);

    /// <summary>
    /// The statement among a problem's texts.
    /// </summary>
    /// <param name="texts">The problem's texts.</param>
    /// <returns>The statement text.</returns>
    private static ProblemText StatementOf(IEnumerable<ProblemText> texts) =>
        texts.Single(text => text.DocumentType == DocumentType.Statement);

    /// <summary>
    /// The solution among a problem's texts.
    /// </summary>
    /// <param name="texts">The problem's texts.</param>
    /// <returns>The solution text.</returns>
    private static ProblemText SolutionOf(IEnumerable<ProblemText> texts) =>
        texts.Single(text => text.DocumentType == DocumentType.Solution);

    /// <summary>
    /// Remote storage that can't be reached, so every upload fails.
    /// </summary>
    private sealed class UnreachableStorage : IFileUploader
    {
        /// <inheritdoc/>
        public string StoreName => "unreachable";

        /// <inheritdoc/>
        public Task UploadAsync(string localFilePath, string key) =>
            // Nothing gets through
            throw new IOException("Remote storage is unreachable.");
    }
}

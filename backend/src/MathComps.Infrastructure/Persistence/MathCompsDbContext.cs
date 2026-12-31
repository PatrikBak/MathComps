using MathComps.Domain.EfCoreEntities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MathComps.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core DbContext for MathComps (PostgreSQL).
/// Configures keys, indexes, relationships, delete behaviors, and database constraints.
/// </summary>
/// <param name="options">DbContext options provided via dependency injection.</param>
public class MathCompsDbContext(DbContextOptions<MathCompsDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Name of the unique index over lower(username), which a rejected write names.
    /// </summary>
    public const string UsernameIndexName = "ux_user_username_lower";

    #region DbSets

    /// <summary>Problems (core content).</summary>
    public DbSet<Problem> Problems => Set<Problem>();

    /// <summary>The competition tree — a whole brand (CZ/SK MO, IMO), or anything nested below one.</summary>
    public DbSet<Competition> Competitions => Set<Competition>();

    /// <summary>Universal seasons (e.g., 2024/2025) used as the primary timeline.</summary>
    public DbSet<Season> Seasons => Set<Season>();

    /// <summary>The texts of the competitions the site hosts, one per node and language.</summary>
    public DbSet<CompetitionText> CompetitionTexts => Set<CompetitionText>();

    /// <summary>Rounds (sittings of one competition in one season), which problems hang off.</summary>
    public DbSet<Round> Rounds => Set<Round>();

    /// <summary>Authors of problems (ordered per problem via join).</summary>
    public DbSet<Author> Authors => Set<Author>();

    /// <summary>Join table for problem–author ordering.</summary>
    public DbSet<ProblemAuthor> ProblemAuthors => Set<ProblemAuthor>();

    /// <summary>The tag vocabulary, one row per tag.</summary>
    public DbSet<Tag> Tags => Set<Tag>();

    /// <summary>Tag names and descriptions, one per tag and language.</summary>
    public DbSet<TagText> TagTexts => Set<TagText>();

    /// <summary>Tags for problems.</summary>
    public DbSet<ProblemTag> ProblemTags => Set<ProblemTag>();

    /// <summary>The runs of a model that wrote notes or tags.</summary>
    public DbSet<ModelRun> ModelRuns => Set<ModelRun>();

    /// <summary>The notes on the problems' solutions, at most one per problem.</summary>
    public DbSet<ProblemNote> ProblemNotes => Set<ProblemNote>();

    /// <summary>Similarity links between problems.</summary>
    public DbSet<ProblemSimilarity> ProblemSimilarities => Set<ProblemSimilarity>();

    /// <summary>Embeddings for problems.</summary>
    public DbSet<ProblemEmbedding> ProblemEmbeddings => Set<ProblemEmbedding>();

    /// <summary>Texts (statements and solutions) for problems in various languages.</summary>
    public DbSet<ProblemText> ProblemTexts => Set<ProblemText>();

    /// <summary>Users synced from Clerk.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>Likes on problems by users.</summary>
    public DbSet<ProblemLike> ProblemLikes => Set<ProblemLike>();

    /// <summary>Mark statuses on problems by users.</summary>
    public DbSet<ProblemMarkStatus> ProblemMarkStatuses => Set<ProblemMarkStatus>();

    /// <summary>Comments on content.</summary>
    public DbSet<Comment> Comments => Set<Comment>();

    /// <summary>Reactions on comments.</summary>
    public DbSet<CommentReaction> CommentReactions => Set<CommentReaction>();

    /// <summary>How far each reader has seen each comment target's discussion.</summary>
    public DbSet<CommentSeenMark> CommentSeenMarks => Set<CommentSeenMark>();

    /// <summary>Join table: comments on problems.</summary>
    public DbSet<ProblemComment> ProblemComments => Set<ProblemComment>();

    /// <summary>Join table: comments on handouts.</summary>
    public DbSet<HandoutComment> HandoutComments => Set<HandoutComment>();

    /// <summary>Join table: comments on news articles.</summary>
    public DbSet<NewsArticleComment> NewsArticleComments => Set<NewsArticleComment>();

    /// <summary>Anchor entity for file-based handouts.</summary>
    public DbSet<Handout> Handouts => Set<Handout>();

    /// <summary>Anchor entity for one environment within a file-based handout.</summary>
    public DbSet<HandoutEnvironment> HandoutEnvironments => Set<HandoutEnvironment>();

    /// <summary>Which environment a defense session defends.</summary>
    public DbSet<HandoutEnvironmentDefense> HandoutEnvironmentDefenses => Set<HandoutEnvironmentDefense>();

    /// <summary>Anchor entity for news articles.</summary>
    public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();

    /// <summary>User-defined problem lists.</summary>
    public DbSet<UserProblemList> UserProblemLists => Set<UserProblemList>();

    /// <summary>Join table: problems in user lists.</summary>
    public DbSet<UserProblemListItem> UserProblemListItems => Set<UserProblemListItem>();

    /// <summary>AI-examiner defense conversations.</summary>
    public DbSet<DefenseSession> DefenseSessions => Set<DefenseSession>();

    /// <summary>Turns within a defense conversation.</summary>
    public DbSet<DefenseTurn> DefenseTurns => Set<DefenseTurn>();

    /// <summary>Replies the examiner drafted on its way to a turn.</summary>
    public DbSet<DefenseTurnAttempt> DefenseTurnAttempts => Set<DefenseTurnAttempt>();

    /// <summary>Model calls the drafts were made by.</summary>
    public DbSet<DefenseAttemptCall> DefenseAttemptCalls => Set<DefenseAttemptCall>();

    /// <summary>What the examiner's turns and the photo readings billed.</summary>
    public DbSet<DefenseSpend> DefenseSpends => Set<DefenseSpend>();

    /// <summary>Photos of handwritten pages students sent in for their defense conversations.</summary>
    public DbSet<DefensePhoto> DefensePhotos => Set<DefensePhoto>();

    /// <summary>Drawings cut out of the defense photos.</summary>
    public DbSet<DefensePhotoCrop> DefensePhotoCrops => Set<DefensePhotoCrop>();

    /// <summary>The students' codes for sending photos from their phones into a composer open elsewhere.</summary>
    public DbSet<DefensePhotoHandoff> DefensePhotoHandoffs => Set<DefensePhotoHandoff>();

    /// <summary>Photos sent from the students' phones to a problem, each waiting for a composer on it.</summary>
    public DbSet<DefensePhotoHandoffPage> DefensePhotoHandoffPages => Set<DefensePhotoHandoffPage>();

    /// <summary>Student reports on individual examiner replies.</summary>
    public DbSet<DefenseTurnReport> DefenseTurnReports => Set<DefenseTurnReport>();

    /// <summary>What students said about their defense conversations.</summary>
    public DbSet<DefenseSessionFeedback> DefenseSessionFeedbacks => Set<DefenseSessionFeedback>();

    /// <summary>What was written down while reviewing defense conversations.</summary>
    public DbSet<AdminNote> AdminNotes => Set<AdminNote>();

    /// <summary>When defense conversations were last read while reviewing.</summary>
    public DbSet<AdminSessionReview> AdminSessionReviews => Set<AdminSessionReview>();

    /// <summary>The batches of competitions the site runs itself.</summary>
    public DbSet<HostedGroup> HostedGroups => Set<HostedGroup>();

    /// <summary>Students' entries into the rounds those groups run.</summary>
    public DbSet<HostedEntry> HostedEntries => Set<HostedEntry>();

    /// <summary>Every version of the grades those entries earn, one grade per entry per problem.</summary>
    public DbSet<HostedGrade> HostedGrades => Set<HostedGrade>();

    /// <summary>Graders' claims on hosted grades, one at most per entry per problem.</summary>
    public DbSet<HostedGradeClaim> HostedGradeClaims => Set<HostedGradeClaim>();

    /// <summary>The changes of marking schemes graders have opened.</summary>
    public DbSet<GradeSchemeSeenMark> GradeSchemeSeenMarks => Set<GradeSchemeSeenMark>();

    /// <summary>Join table: comments in the conversations between graders and a student about one problem.</summary>
    public DbSet<HostedGradeComment> HostedGradeComments => Set<HostedGradeComment>();

    /// <summary>
    /// What the AI made of each problem it graded ahead of the graders.
    /// </summary>
    public DbSet<PreGrading> PreGradings => Set<PreGrading>();

    /// <summary>
    /// What the AI proposes to graders for each solution.
    /// </summary>
    public DbSet<GradeProposal> GradeProposals => Set<GradeProposal>();

    /// <summary>
    /// The points of the grade proposals.
    /// </summary>
    public DbSet<GradeProposalPoint> GradeProposalPoints => Set<GradeProposalPoint>();

    /// <summary>
    /// The messages the proposals' points rest on.
    /// </summary>
    public DbSet<GradeProposalPointTurn> GradeProposalPointTurns => Set<GradeProposalPointTurn>();

    /// <summary>
    /// What the grade proposals say the examiner got wrong.
    /// </summary>
    public DbSet<GradeProposalRemark> GradeProposalRemarks => Set<GradeProposalRemark>();

    /// <summary>The notices of new messages in grade conversations, each waiting for a mail to claim it.</summary>
    public DbSet<GradeMessageNotice> GradeMessageNotices => Set<GradeMessageNotice>();

    /// <summary>The mails the site sends, and the record of each.</summary>
    public DbSet<OutgoingMail> OutgoingMails => Set<OutgoingMail>();

    /// <summary>Links from a defense session to the problem it defends.</summary>
    public DbSet<ProblemDefense> ProblemDefenses => Set<ProblemDefense>();

    /// <summary>What students say about their own solutions, one claim per student per problem.</summary>
    public DbSet<ProblemSelfAssessment> ProblemSelfAssessments => Set<ProblemSelfAssessment>();

    /// <summary>The groups picking problems, each with its own categories, pool and boards.</summary>
    public DbSet<Organization> Organizations => Set<Organization>();

    /// <summary>The email addresses on the organizations' lists.</summary>
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();

    /// <summary>The categories the organizations pick problems for.</summary>
    public DbSet<OrganizationCategory> OrganizationCategories => Set<OrganizationCategory>();

    /// <summary>The members made leads of their organizations' categories.</summary>
    public DbSet<CategoryLead> CategoryLeads => Set<CategoryLead>();

    /// <summary>Problems proposed for the hosted competitions' papers.</summary>
    public DbSet<Proposal> Proposals => Set<Proposal>();

    /// <summary>Join table: the reviewers' comments on the proposals.</summary>
    public DbSet<ProposalComment> ProposalComments => Set<ProposalComment>();

    /// <summary>The reviewers' ratings of the proposals.</summary>
    public DbSet<ProposalRating> ProposalRatings => Set<ProposalRating>();

    /// <summary>The difficulties the reviewers' ratings give the proposals, one per scale.</summary>
    public DbSet<ProposalRatingDifficulty> ProposalRatingDifficulties => Set<ProposalRatingDifficulty>();

    /// <summary>Join table: the categories the reviewers recommend the proposals for.</summary>
    public DbSet<ProposalRecommendation> ProposalRecommendations => Set<ProposalRecommendation>();

    /// <summary>Join table: the papers with no category the reviewers recommend the proposals for.</summary>
    public DbSet<ProposalPaperRecommendation> ProposalPaperRecommendations => Set<ProposalPaperRecommendation>();

    /// <summary>The boards papers are selected on.</summary>
    public DbSet<SelectionBoard> SelectionBoards => Set<SelectionBoard>();

    /// <summary>The papers on the selection boards.</summary>
    public DbSet<SelectionPaper> SelectionPapers => Set<SelectionPaper>();

    /// <summary>Join table: the reviewers' comments on the papers.</summary>
    public DbSet<SelectionPaperComment> SelectionPaperComments => Set<SelectionPaperComment>();

    /// <summary>The filled slots of the draft papers.</summary>
    public DbSet<SelectionSlot> SelectionSlots => Set<SelectionSlot>();

    #endregion DbSets

    #region OnConfiguring

    /// <summary>
    /// Apply provider-wide options. We intentionally apply snake_case naming so
    /// database identifiers (tables, columns, indexes, FKs) default to snake_case
    /// even if the convention wasn't set at DI registration.
    /// </summary>
    /// <param name="optionsBuilder">Options builder for configuring provider-wide settings.</param>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        // This does not require a connection string; it just registers a naming-convention plugin.
        optionsBuilder.UseSnakeCaseNamingConvention();

        // Configure pgvector support for Vector types
        // This is required for mapping Vector properties to vector columns
        optionsBuilder.UseNpgsql(options => options.UseVector());
    }

    #endregion OnConfiguring

    #region OnModelCreating

    /// <summary>
    /// Builds the condition holding a text column to something a reader could act on. It names every whitespace
    /// character it strips, since the one-argument <c>btrim</c> strips only spaces and would let a lone tab pass
    /// for text, and coalesces because a check constraint lets a null through on its own.
    /// </summary>
    /// <param name="column">The column the condition holds.</param>
    /// <returns>The check-constraint condition.</returns>
    private static string CarriesText(string column) => $@"coalesce(btrim({column}, E' \t\n\r\f'), '') <> ''";

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        #region Provider extensions & global conventions

        // Ensure pg_trgm extension is present for trigram indexes (LIKE/ILIKE/regex accelerators).
        // EF migrations will emit "CREATE EXTENSION IF NOT EXISTS pg_trgm;"
        modelBuilder.HasPostgresExtension("pg_trgm");

        // Enable unaccent extension for diacritic-insensitive text search.
        // Allows searching "cafe" to match "café", "pôžitok" to match "pozitok", etc.
        modelBuilder.HasPostgresExtension("unaccent");

        // Enable pgvector extension for vector similarity search operations.
        // Required for storing and querying vector embeddings efficiently.
        modelBuilder.HasPostgresExtension("vector");

        // Register custom database function for PostgreSQL's immutable_unaccent().
        // This allows EF Core to translate our C# method calls to SQL immutable_unaccent() function calls.
        // We use immutable_unaccent to match the index and ensure consistent behavior.
        var unaccentMethod = typeof(Extensions.PostgresDbFunctions)
            .GetMethod(nameof(Extensions.PostgresDbFunctions.Unaccent))!;

        modelBuilder.HasDbFunction(unaccentMethod)
            .HasName("immutable_unaccent")
            .HasSchema("public");

        // Register the function keying a defense conversation to the examiner settings it ran on, so grouping
        // conversations by their settings and filtering to one set of them come out as the same SQL expression.
        var examinerConfigVersionMethod = typeof(Extensions.PostgresDbFunctions)
            .GetMethod(nameof(Extensions.PostgresDbFunctions.ExaminerConfigVersion))!;

        modelBuilder.HasDbFunction(examinerConfigVersionMethod)
            .HasName("examiner_config_version")
            .HasSchema("public")
            // Postgres declares the argument as jsonb while the CLR side carries the snapshot as a string.
            // A bare column argument needs no cast and resolves anyway; anything else renders as text and
            // fails at runtime with no such function, so the store type is pinned rather than inferred.
            .HasParameter("examinerConfig").HasStoreType("jsonb");

        // IDs (Guid v7) are generated client-side in entities; tell EF the store does NOT generate them.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // The entity's own id, if it has one
            var idProp = entityType.FindProperty("Id");

            // Only the Guid ids the entities mint themselves
            if (idProp is { ClrType: var type } && type == typeof(Guid))
                idProp.ValueGenerated = ValueGenerated.Never;
        }

        #endregion Provider extensions & global conventions

        #region Competition

        modelBuilder.Entity<Competition>(e =>
        {
            // The path addresses a competition across the whole tree, so it also carries sibling-slug uniqueness.
            e.HasIndex(x => x.Path).IsUnique().HasDatabaseName("ux_competition_path");

            // Siblings occupy distinct positions under their parent.
            e.HasIndex(x => new { x.ParentId, x.SortOrder })
             .IsUnique()
             .HasFilter("\"parent_id\" IS NOT NULL")
             .HasDatabaseName("ux_competition_parent_sort_order");

            // The roots need their own index: a null parent groups no rows, so the pair above never binds them.
            e.HasIndex(x => x.SortOrder)
             .IsUnique()
             .HasFilter("\"parent_id\" IS NULL")
             .HasDatabaseName("ux_competition_root_sort_order");

            e.ToTable(t =>
            {
                // DB-side invariant mirror of [Range] attributes in code.
                t.HasCheckConstraint("ck_competition_sort_order_positive", "\"sort_order\" > 0");

                // A hyphen joins a slug to its parent's path, so one inside a slug would make a path ambiguous:
                // `a-b` under `csmo` reads as the `csmo-a` branch.
                t.HasCheckConstraint("ck_competition_slug_has_no_hyphen", "position('-' in \"slug\") = 0");
            });

            e.HasMany(x => x.Children)
             .WithOne(x => x.Parent)
             .HasForeignKey(x => x.ParentId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion Competition

        #region CompetitionText

        modelBuilder.Entity<CompetitionText>(e =>
        {
            // One text per node and language.
            e.HasKey(text => new { text.CompetitionPath, text.Language });

            e.ToTable(t =>
            {
                // A name nobody can read is no name.
                t.HasCheckConstraint(
                    "ck_competition_text_names_not_blank",
                    $"{CarriesText("short_name")} AND {CarriesText("full_name")}");

                // A URL name and a description are either there or null, never blank.
                t.HasCheckConstraint(
                    "ck_competition_text_optional_not_blank",
                    $"(url_slug IS NULL OR {CarriesText("url_slug")}) "
                    + $"AND (description IS NULL OR {CarriesText("description")})");
            });
        });

        #endregion CompetitionText

        #region Season

        modelBuilder.Entity<Season>(e =>
        {
            // Single season per start_year (prevents duplicates like two 2024/25 seasons).
            e.HasIndex(s => s.StartYear)
             .IsUnique()
             .HasDatabaseName("ux_season_start_year");

            // Keep EditionNumber unique across seasons for clean "ročník" mapping.
            e.HasIndex(s => s.EditionNumber)
             .IsUnique()
             .HasDatabaseName("ux_season_edition_number");

            // DB-side invariants
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_season_start_year_sane", "\"start_year\" >= 1900");
                t.HasCheckConstraint("ck_season_edition_positive", "\"edition_number\" > 0");
            });
        });

        #endregion Season

        #region Round (Competition x Season)

        modelBuilder.Entity<Round>(e =>
        {
            // One sitting per competition and season, at whatever depth the competition sits.
            e.HasIndex(x => new { x.CompetitionId, x.SeasonId })
             .IsUnique()
             .HasDatabaseName("ux_round_competition_season");

            e.HasOne(x => x.Competition)
             .WithMany()
             .HasForeignKey(x => x.CompetitionId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Season)
             .WithMany(s => s.Rounds)
             .HasForeignKey(x => x.SeasonId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion Round (Competition x Season)

        #region Tag

        modelBuilder.Entity<Tag>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ux_tag_slug");

            // The tag's id with its type, a key the tag rows point at so their copy of the type matches the tag's. EF
            // then refuses to change a tracked tag's type, so a retype goes through an update query.
            e.HasAlternateKey(tag => new { tag.Id, tag.TagType });
        });

        #endregion Tag

        #region TagText

        modelBuilder.Entity<TagText>(e =>
        {
            // One text per tag and language
            e.HasKey(text => new { text.TagId, text.Language });

            // A tag's texts go with it
            e.HasOne(text => text.Tag)
             .WithMany(tag => tag.Texts)
             .HasForeignKey(text => text.TagId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion TagText

        #region Author

        modelBuilder.Entity<Author>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ux_author_slug");
        });

        #endregion Author

        #region Problem

        modelBuilder.Entity<Problem>(e =>
        {
            // Problem belongs to exactly one round.
            e.HasOne(p => p.Round)
             .WithMany(r => r.Problems)
             .HasForeignKey(p => p.RoundId);

            e.HasMany(p => p.Likes)
             .WithOne(l => l.Problem)
             .HasForeignKey(l => l.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(p => p.MarkStatuses)
             .WithOne(ms => ms.Problem)
             .HasForeignKey(ms => ms.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Within the same round, problem numbers must be unique.
            e.HasIndex(p => new { p.RoundId, p.Number })
             .IsUnique()
             .HasDatabaseName("ux_problem_round_number");

            // DB-side guard mirroring [Range]
            e.ToTable(t => t.HasCheckConstraint("ck_problem_number_positive", "\"number\" > 0"));

            // Texts relationship
            e.HasMany(p => p.Texts)
             .WithOne(pt => pt.Problem)
             .HasForeignKey(pt => pt.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion Problem

        #region ProblemEmbedding

        modelBuilder.Entity<ProblemEmbedding>(e =>
        {
            // Relationship to problem text
            e.HasOne(pe => pe.ProblemText)
             .WithMany(pt => pt.Embeddings)
             .HasForeignKey(pe => pe.ProblemTextId)
             .OnDelete(DeleteBehavior.Cascade);

            // Unique constraint: one embedding per problem text, embedding type, and model
            e.HasIndex(pe => new { pe.ProblemTextId, pe.EmbeddingType, pe.ModelName })
             .IsUnique()
             .HasDatabaseName("ux_problem_embedding_text_embedding_model");

            // Index for efficient lookup by problem text
            e.HasIndex(pe => pe.ProblemTextId)
             .HasDatabaseName("ix_problem_embedding_problem_text_id");

            // Vector index for semantic similarity search using cosine distance.
            e.HasIndex(pe => pe.Embedding)
             .HasDatabaseName("ix_problem_embedding_cosine")
             .HasMethod("ivfflat")
             .HasOperators("vector_cosine_ops")
             .HasStorageParameter("lists", 100);
        });

        #endregion ProblemEmbedding

        #region ProblemText

        modelBuilder.Entity<ProblemText>(e =>
        {
            // Relationship to problem
            e.HasOne(pt => pt.Problem)
             .WithMany(p => p.Texts)
             .HasForeignKey(pt => pt.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Unique constraint: one text per problem, document type, and language
            e.HasIndex(pt => new { pt.ProblemId, pt.DocumentType, pt.Language })
             .IsUnique()
             .HasDatabaseName("ux_problem_text_problem_document_language");

            // Index for efficient lookup by problem
            e.HasIndex(pt => pt.ProblemId)
             .HasDatabaseName("ix_problem_text_problem_id");

            // GIN trigram index backing the accent-insensitive free-text search over the markdown.
            // The actual SQL is created in migration RetireLegacyProblemTextColumns.
            e.HasIndex(pt => pt.MarkdownText)
             .HasDatabaseName("ix_problem_text_search_trgm")
             .HasAnnotation("Npgsql:IndexExpression", "immutable_unaccent(markdown_text)")
             .HasMethod("gin")
             .HasOperators("gin_trgm_ops");

            // Check constraint: for each (ProblemId, DocumentType), either all texts are automated
            // or exactly one text is original (IsOriginal = true)
            // This ensures: COUNT(*) = 0 OR COUNT(*) WHERE IsOriginal = true = 1
            // We implement this via a unique partial index: only one original text per (problem, document type)
            e.HasIndex(pt => new { pt.ProblemId, pt.DocumentType })
             .IsUnique()
             .HasFilter("is_original = true")
             .HasDatabaseName("ux_problem_text_one_original_per_problem_document");

            // Partial covering index for optimized statement lookup by language preference.
            e.HasIndex(pt => new { pt.ProblemId, pt.Language, pt.IsOriginal })
             .HasDatabaseName("ix_problem_text_statement_lookup")
             .HasFilter("document_type = 'statement'")
             .IncludeProperties(pt => pt.MarkdownText);

            // Embeddings relationship
            e.HasMany(pt => pt.Embeddings)
             .WithOne(pe => pe.ProblemText)
             .HasForeignKey(pe => pe.ProblemTextId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion ProblemText

        #region ProblemAuthor (ordered join)

        modelBuilder.Entity<ProblemAuthor>(e =>
        {
            e.HasKey(x => new { x.ProblemId, x.AuthorId });

            e.HasOne(pa => pa.Problem)
             .WithMany(p => p.ProblemAuthors)
             .HasForeignKey(pa => pa.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(pa => pa.Author)
             .WithMany(a => a.ProblemAuthors)
             .HasForeignKey(pa => pa.AuthorId)
             .OnDelete(DeleteBehavior.Restrict);

            // Efficient lookup: all problems by a given author.
            e.HasIndex(x => x.AuthorId).HasDatabaseName("ix_problem_author_author_id");

            // Enforce per-problem author order uniqueness
            e.HasIndex(x => new { x.ProblemId, x.Ordinal })
             .IsUnique()
             .HasDatabaseName("ux_problem_author_problem_ordinal");

            // Enforce per-problem author order positivity
            e.ToTable(t => t.HasCheckConstraint("ck_problem_author_order_positive", "\"ordinal\" > 0"));
        });

        #endregion ProblemAuthor (ordered join)

        #region ProblemTag

        modelBuilder.Entity<ProblemTag>(e =>
        {
            e.ToTable("problem_tag", t =>
            {
                // A tag names at most one origin: a person or a run, or neither when it came with its problem's import
                t.HasCheckConstraint(
                    "ck_problem_tag_one_origin", "num_nonnulls(\"added_by_user_id\", \"added_by_run_id\") <= 1");

                // A removal names the person who made it, and a tag still on its problem names nobody
                t.HasCheckConstraint(
                    "ck_problem_tag_removed_by_whom", "(\"removed_at\" IS NULL) = (\"removed_by_user_id\" IS NULL)");

                // Only a technique tag says whether its idea is key
                t.HasCheckConstraint(
                    "ck_problem_tag_key_on_technique", "\"is_key\" IS NULL OR \"tag_type\" = 'technique'");

                // A tag a person put on records when they did
                t.HasCheckConstraint(
                    "ck_problem_tag_person_add_has_time", "\"added_by_user_id\" IS NULL OR \"added_at\" IS NOT NULL");
            });

            e.HasKey(x => new { x.ProblemId, x.TagId });

            e.HasOne(problemTag => problemTag.Problem)
             .WithMany(problem => problem.ProblemTagsAll)
             .HasForeignKey(problemTag => problemTag.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // The tag, matched on its type too, so the row's copy of the type is the tag's own. The migration adds ON
            // UPDATE CASCADE, which EF can't model, so a retype carries over to the rows.
            e.HasOne(problemTag => problemTag.Tag)
             .WithMany(tag => tag.ProblemTagsAll)
             .HasForeignKey(problemTag => new { problemTag.TagId, problemTag.TagType })
             .HasPrincipalKey(tag => new { tag.Id, tag.TagType })
             .OnDelete(DeleteBehavior.Cascade);

            // Efficient lookup: all problems with a given tag.
            e.HasIndex(problemTag => new { problemTag.TagId, problemTag.TagType })
             .HasDatabaseName("ix_problem_tag_tag_id_tag_type");

            // Efficient lookup: all tags of a given problem.
            e.HasIndex(x => x.ProblemId).HasDatabaseName("ix_problem_tag_problem_id");

            // The person who put the tag there, restricted so a tag can't lose the person standing behind it
            e.HasOne(problemTag => problemTag.AddedByUser)
             .WithMany()
             .HasForeignKey(problemTag => problemTag.AddedByUserId)
             .OnDelete(DeleteBehavior.Restrict);

            // The kind of run that put the tag there, a column only the database fills in: tags when a run did
            const string addedByRunOutput = "AddedByRunOutput";
            e.Property<ModelRunOutput?>(addedByRunOutput).HasComputedColumnSql(
                "CASE WHEN added_by_run_id IS NOT NULL THEN 'tags'::model_run_output END", stored: true);

            // The run that put the tag there, matched on that kind too, so a tag points only at a tags run. Restricted
            // so a tag can't lose the run standing behind it.
            e.HasOne(problemTag => problemTag.AddedByRun)
             .WithMany()
             .HasForeignKey(nameof(ProblemTag.AddedByRunId), addedByRunOutput)
             .HasPrincipalKey(nameof(ModelRun.Id), nameof(ModelRun.Output))
             .OnDelete(DeleteBehavior.Restrict);

            // The person who took the tag off, restricted so a removal can't lose who made it
            e.HasOne(problemTag => problemTag.RemovedByUser)
             .WithMany()
             .HasForeignKey(problemTag => problemTag.RemovedByUserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion ProblemTag

        #region ModelRun

        modelBuilder.Entity<ModelRun>(e =>
        {
            e.ToTable(t =>
            {
                // A run names the model it ran on
                t.HasCheckConstraint("ck_model_run_model_carries_text", CarriesText("model"));

                // A run holds the prompt its model was sent
                t.HasCheckConstraint("ck_model_run_prompt_carries_text", CarriesText("prompt"));

                // A run that asked for no effort stores null, so a blank never stands in for it
                t.HasCheckConstraint(
                    "ck_model_run_reasoning_effort_carries_text",
                    $"reasoning_effort IS NULL OR {CarriesText("reasoning_effort")}");
            });

            // The run's id with what it wrote, a key the tags and notes point at so each points only at a run of its
            // own kind. EF then refuses to change a tracked run's output.
            e.HasAlternateKey(run => new { run.Id, run.Output });
        });

        #endregion ModelRun

        #region ProblemNote

        modelBuilder.Entity<ProblemNote>(e =>
        {
            // A problem has one note, so its own id doubles as this row's key
            e.HasKey(note => note.ProblemId);

            // A note without a block says nothing about the problem, so it should never have been written
            e.ToTable(t => t.HasCheckConstraint(
                "ck_problem_note_has_blocks", "coalesce(jsonb_array_length(\"blocks\"), 0) > 0"));

            // The problem, its note going with it
            e.HasOne(note => note.Problem)
             .WithOne()
             .HasForeignKey<ProblemNote>(note => note.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // The kind of run a note comes from, a column only the database fills in, always notes
            const string runOutput = "RunOutput";
            e.Property<ModelRunOutput>(runOutput).HasComputedColumnSql("'notes'::model_run_output", stored: true);

            // The run that wrote the note, matched on that kind too, so a note points only at a notes run. Restricted
            // so a note can't lose the run standing behind it.
            e.HasOne(note => note.Run)
             .WithMany()
             .HasForeignKey(nameof(ProblemNote.RunId), runOutput)
             .HasPrincipalKey(nameof(ModelRun.Id), nameof(ModelRun.Output))
             .OnDelete(DeleteBehavior.Restrict);

            // The blocks, stored whole as one JSON document, each block's kind by name
            e.OwnsMany(note => note.Blocks, blocks =>
            {
                blocks.ToJson();
                blocks.Property(block => block.Kind).HasConversion<string>();
                blocks.OwnsMany(block => block.Bullets);
            });
        });

        #endregion ProblemNote

        #region ProblemSimilarity

        modelBuilder.Entity<ProblemSimilarity>(e =>
        {
            // Symmetry policy: store both directions (A->B and B->A) to speed lookups,
            // while keeping each directed pair unique and forbidding self-links.
            e.HasKey(x => new { x.SourceProblemId, x.SimilarProblemId });

            // Problem is similar to many problems
            e.HasOne(x => x.SourceProblem)
             .WithMany(p => p.SimilarProblems)
             .HasForeignKey(x => x.SourceProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Problem is similar from many problems
            e.HasOne(x => x.SimilarProblem)
             .WithMany(p => p.AppearsInProblems)
             .HasForeignKey(x => x.SimilarProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Reject self-links.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_problem_similarity_not_self", "\"source_problem_id\" <> \"similar_problem_id\""));

            // Inbound lookup for "who points to this problem"
            e.HasIndex(x => x.SimilarProblemId).HasDatabaseName("ix_problem_similarity_similar_problem_id");

            // Configure automatic JSON serialization for SimilarityComponents.
            // EF Core will automatically serialize/deserialize the Components property as JSON.
            e.OwnsOne(x => x.Components, components => components.ToJson());
        });

        #endregion ProblemSimilarity

        #region User

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.ExternalId).IsUnique().HasDatabaseName("ux_user_external_id");

            // A username is one person's however they capitalized it, so its uniqueness is enforced by a unique
            // index over lower(username). That is an expression index, which HasIndex cannot express, so the
            // migration writes it directly and it does not appear in the model. Its name is UsernameIndexName.
        });

        #endregion User

        #region ProblemLike

        modelBuilder.Entity<ProblemLike>(e =>
        {
            // Composite primary key: a user can only like a problem once
            e.HasKey(pl => new { pl.UserId, pl.ProblemId });

            // Foreign key to User with cascade delete
            e.HasOne(pl => pl.User)
             .WithMany()
             .HasForeignKey(pl => pl.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // Foreign key to Problem with cascade delete
            e.HasOne(pl => pl.Problem)
             .WithMany(p => p.Likes)
             .HasForeignKey(pl => pl.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Index on ProblemId for efficient lookup of all likes for a problem
            e.HasIndex(pl => pl.ProblemId).HasDatabaseName("ix_problem_like_problem_id");

            // Index on UserId for efficient lookup of all likes by a user
            e.HasIndex(pl => pl.UserId).HasDatabaseName("ix_problem_like_user_id");
        });

        #endregion ProblemLike

        #region ProblemMarkStatus

        modelBuilder.Entity<ProblemMarkStatus>(e =>
        {
            // Composite primary key: a user can only mark a problem once
            e.HasKey(ms => new { ms.UserId, ms.ProblemId });

            // Foreign key to User with cascade delete
            e.HasOne(ms => ms.User)
             .WithMany()
             .HasForeignKey(ms => ms.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // Foreign key to Problem with cascade delete
            e.HasOne(ms => ms.Problem)
             .WithMany(p => p.MarkStatuses)
             .HasForeignKey(ms => ms.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // Index on ProblemId for efficient lookup of all marks for a problem
            e.HasIndex(ms => ms.ProblemId).HasDatabaseName("ix_problem_mark_status_problem_id");

            // Index on UserId for efficient lookup of all marks by a user
            e.HasIndex(ms => ms.UserId).HasDatabaseName("ix_problem_mark_status_user_id");
        });

        #endregion ProblemMarkStatus

        #region Comment

        modelBuilder.Entity<Comment>(e =>
        {
            // Threading (self-reference)
            e.HasOne(c => c.ParentComment)
             .WithMany(c => c.Replies)
             .HasForeignKey(c => c.ParentCommentId)
             .OnDelete(DeleteBehavior.Restrict);

            // Edit versioning (self-reference)
            e.HasOne(c => c.PreviousVersion)
             .WithMany()
             .HasForeignKey(c => c.PreviousVersionId)
             .OnDelete(DeleteBehavior.Restrict);

            // Author
            e.HasOne(c => c.Author)
             .WithMany()
             .HasForeignKey(c => c.AuthorId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(c => c.ParentCommentId).HasDatabaseName("ix_comment_parent_id");
            e.HasIndex(c => c.AuthorId).HasDatabaseName("ix_comment_author_id");
        });

        #endregion Comment

        #region CommentReaction

        modelBuilder.Entity<CommentReaction>(e =>
        {
            // One reaction per user per comment
            e.HasKey(cr => new { cr.UserId, cr.CommentId });

            // The reacting user, whose reactions go with their account
            e.HasOne(cr => cr.User)
             .WithMany()
             .HasForeignKey(cr => cr.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // The comment reacted to, whose reactions go with it
            e.HasOne(cr => cr.Comment)
             .WithMany(c => c.Reactions)
             .HasForeignKey(cr => cr.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            // A comment's reactions, looked up by its id
            e.HasIndex(cr => cr.CommentId).HasDatabaseName("ix_comment_reaction_comment_id");
        });

        #endregion CommentReaction

        #region CommentSeenMark

        modelBuilder.Entity<CommentSeenMark>(e =>
        {
            // One mark per reader per target
            e.HasKey(mark => new { mark.UserId, mark.TargetType, mark.TargetId });

            // The reader, whose marks go with their account
            e.HasOne(mark => mark.User)
             .WithMany()
             .HasForeignKey(mark => mark.UserId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion CommentSeenMark

        #region ProblemComment

        modelBuilder.Entity<ProblemComment>(e =>
        {
            e.HasKey(pc => new { pc.ProblemId, pc.CommentId });

            e.HasOne(pc => pc.Problem)
             .WithMany(p => p.ProblemComments)
             .HasForeignKey(pc => pc.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(pc => pc.Comment)
             .WithMany()
             .HasForeignKey(pc => pc.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            // Each comment belongs to at most one problem
            e.HasIndex(pc => pc.CommentId).IsUnique().HasDatabaseName("ux_problem_comment_comment_id");
        });

        #endregion ProblemComment

        #region HandoutComment

        modelBuilder.Entity<HandoutComment>(e =>
        {
            e.HasKey(hc => new { hc.HandoutId, hc.CommentId });

            e.HasOne(hc => hc.Handout)
             .WithMany(h => h.Comments)
             .HasForeignKey(hc => hc.HandoutId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(hc => hc.Comment)
             .WithMany()
             .HasForeignKey(hc => hc.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(hc => hc.CommentId).IsUnique().HasDatabaseName("ux_handout_comment_comment_id");
        });

        #endregion HandoutComment

        #region NewsArticleComment

        modelBuilder.Entity<NewsArticleComment>(e =>
        {
            e.HasKey(nc => new { nc.NewsArticleId, nc.CommentId });

            e.HasOne(nc => nc.NewsArticle)
             .WithMany(n => n.Comments)
             .HasForeignKey(nc => nc.NewsArticleId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(nc => nc.Comment)
             .WithMany()
             .HasForeignKey(nc => nc.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(nc => nc.CommentId).IsUnique().HasDatabaseName("ux_news_article_comment_comment_id");
        });

        #endregion NewsArticleComment

        #region Handout

        modelBuilder.Entity<Handout>(e =>
        {
            e.HasIndex(h => h.ContentId).IsUnique().HasDatabaseName("ux_handout_content_id");
        });

        #endregion Handout

        #region HandoutEnvironment

        modelBuilder.Entity<HandoutEnvironment>(e =>
        {
            // Environments belong to their handout, cascading so deleting it drops them.
            e.HasOne(env => env.Handout)
             .WithMany(h => h.Environments)
             .HasForeignKey(env => env.HandoutId)
             .OnDelete(DeleteBehavior.Cascade);

            // An environment's id is only unique within its own handout, not site-wide.
            e.HasIndex(env => new { env.HandoutId, env.ContentId })
             .IsUnique()
             .HasDatabaseName("ux_handout_environment_handout_id_content_id");
        });

        #endregion HandoutEnvironment

        #region HandoutEnvironmentDefense

        modelBuilder.Entity<HandoutEnvironmentDefense>(e =>
        {
            // A session defends one target, so its own id doubles as this row's key.
            e.HasKey(defense => defense.DefenseSessionId);

            // Pinned to DefenseTargetKind.Handout, which is the 0 the constraint holds.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_handout_environment_defense_target_kind", "\"target_kind\" = 0"));

            // The session this row extends, sharing its id as this table's own key. The kind is part of that
            // foreign key, which is what DefenseTargetKind is stored for.
            e.HasOne(defense => defense.DefenseSession)
             .WithOne(session => session.EnvironmentTarget)
             .HasForeignKey<HandoutEnvironmentDefense>(
                 defense => new { defense.DefenseSessionId, defense.TargetKind })
             .HasPrincipalKey<DefenseSession>(session => new { session.Id, session.TargetKind })
             .OnDelete(DeleteBehavior.Cascade);

            // Defenses belong to their environment, cascading so deleting it drops them.
            e.HasOne(defense => defense.HandoutEnvironment)
             .WithMany(env => env.Defenses)
             .HasForeignKey(defense => defense.HandoutEnvironmentId)
             .OnDelete(DeleteBehavior.Cascade);

            // A user's history for one environment is the list query.
            e.HasIndex(defense => defense.HandoutEnvironmentId)
             .HasDatabaseName("ix_handout_environment_defense_handout_environment_id");
        });

        #endregion HandoutEnvironmentDefense

        #region HostedGroup

        modelBuilder.Entity<HostedGroup>(e =>
        {
            // What the import addresses a group by, so re-applying its drafts updates the group rather than
            // creating a second one.
            e.HasIndex(group => group.Slug)
             .IsUnique()
             .HasDatabaseName("ux_hosted_group_slug");

            // DB-side invariants
            e.ToTable(t => t.HasCheckConstraint(
                "ck_hosted_group_problem_count_positive", "\"problem_count\" > 0"));

            // The rounds the group runs. Restricted: a group whose rounds still hold problems is not something a
            // delete should quietly take with it.
            e.HasMany(group => group.Rounds)
             .WithOne(round => round.HostedGroup)
             .HasForeignKey(round => round.HostedGroupId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion HostedGroup

        #region HostedEntry

        modelBuilder.Entity<HostedEntry>(e =>
        {
            // Owner of the entry, cascading so deleting a user drops their entries.
            e.HasOne(entry => entry.User)
             .WithMany()
             .HasForeignKey(entry => entry.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // The round entered. Restricted, an entry being the record a result is eventually read from.
            e.HasOne(entry => entry.Round)
             .WithMany()
             .HasForeignKey(entry => entry.RoundId)
             .OnDelete(DeleteBehavior.Restrict);

            // Every read starts from the student and the round they are looking at, and there is one row to
            // find: re-entry resets it rather than adding another. Unique, so two simultaneous presses cannot
            // both read no row and then both write one.
            e.HasIndex(entry => new { entry.UserId, entry.RoundId })
             .IsUnique()
             .HasDatabaseName("ux_hosted_entry_user_id_round_id");

            // An entry exists because it was spent, so exactly one of the two ways is stamped. A row with
            // neither is an entry nothing bought, which every reader of the pair would then have to allow for.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_hosted_entry_sat_or_forfeited",
                "(\"started_at\" IS NULL) <> (\"forfeited_at\" IS NULL)"));
        });

        #endregion HostedEntry

        #region HostedGrade

        modelBuilder.Entity<HostedGrade>(e =>
        {
            // The entry graded, cascading, since a grade means nothing without the run it was given for.
            e.HasOne(grade => grade.Entry)
             .WithMany()
             .HasForeignKey(grade => grade.EntryId)
             .OnDelete(DeleteBehavior.Cascade);

            // The problem graded. Restricted, on the same terms as the conversations the grade was read from: a
            // grade given under an entry must outlive any tidying of the archive row it was given against.
            e.HasOne(grade => grade.Problem)
             .WithMany()
             .HasForeignKey(grade => grade.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // Who wrote the version, restricted so a mark can't lose the grader standing behind it.
            e.HasOne(grade => grade.Author)
             .WithMany()
             .HasForeignKey(grade => grade.AuthorId)
             .OnDelete(DeleteBehavior.Restrict);

            // Every read wants the newest version of one entry's grade on one problem. Unique, so exactly one
            // version is ever the newest.
            e.HasIndex(grade => new { grade.EntryId, grade.ProblemId, grade.CreatedAt })
             .IsUnique()
             .HasDatabaseName("ux_hosted_grade_entry_id_problem_id_created_at");

            // DB-side invariants
            e.ToTable(t =>
            {
                // A mark from 0 to the ceiling, when there is one
                t.HasCheckConstraint(
                    "ck_hosted_grade_mark_in_range", $"\"mark\" BETWEEN 0 AND {HostedGrade.MaxMark}");

                // Help that is a part of the mark, and none without one
                t.HasCheckConstraint(
                    "ck_hosted_grade_help_within_mark", "\"help\" BETWEEN 0 AND coalesce(\"mark\", 0)");

                // Nothing settled that carries no mark to settle
                t.HasCheckConstraint(
                    "ck_hosted_grade_final_has_mark", "NOT \"is_final\" OR \"mark\" IS NOT NULL");
            });
        });

        #endregion HostedGrade

        #region HostedGradeClaim

        modelBuilder.Entity<HostedGradeClaim>(e =>
        {
            // One claim per grade, so the database refuses a second holder.
            e.HasKey(claim => new { claim.EntryId, claim.ProblemId });

            // The entry, cascading, since a claim is only a note between graders and means nothing without it.
            e.HasOne(claim => claim.Entry)
             .WithMany()
             .HasForeignKey(claim => claim.EntryId)
             .OnDelete(DeleteBehavior.Cascade);

            // The problem, cascading, since a claim means nothing without its problem.
            e.HasOne(claim => claim.Problem)
             .WithMany()
             .HasForeignKey(claim => claim.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // The grader holding it, restricted like a grade's author.
            e.HasOne(claim => claim.Grader)
             .WithMany()
             .HasForeignKey(claim => claim.GraderId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        #endregion HostedGradeClaim

        #region GradeSchemeSeenMark

        modelBuilder.Entity<GradeSchemeSeenMark>(e =>
        {
            // One mark per grader per change
            e.HasKey(mark => new { mark.GraderId, mark.ProblemId, mark.SchemeSince, mark.NewerSchemeSince });

            // The grader, whose marks go with their account
            e.HasOne(mark => mark.Grader)
             .WithMany()
             .HasForeignKey(mark => mark.GraderId)
             .OnDelete(DeleteBehavior.Cascade);

            // The problem, whose marks go with it
            e.HasOne(mark => mark.Problem)
             .WithMany()
             .HasForeignKey(mark => mark.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion GradeSchemeSeenMark

        #region HostedGradeComment

        modelBuilder.Entity<HostedGradeComment>(e =>
        {
            // One link per comment in one conversation
            e.HasKey(link => new { link.EntryId, link.ProblemId, link.CommentId });

            // The entry the conversation is with, cascading like the grade does
            e.HasOne(link => link.Entry)
             .WithMany()
             .HasForeignKey(link => link.EntryId)
             .OnDelete(DeleteBehavior.Cascade);

            // The problem it is about, restricted on the same terms as the grade
            e.HasOne(link => link.Problem)
             .WithMany()
             .HasForeignKey(link => link.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // The comment, going with it
            e.HasOne(link => link.Comment)
             .WithMany()
             .HasForeignKey(link => link.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            // Each comment belongs to at most one conversation
            e.HasIndex(link => link.CommentId).IsUnique().HasDatabaseName("ux_hosted_grade_comment_comment_id");
        });

        #endregion HostedGradeComment

        #region PreGrading

        modelBuilder.Entity<PreGrading>(e =>
        {
            // The problem graded, cascading, since a suggestion means nothing without it.
            e.HasOne(preGrading => preGrading.Problem)
             .WithMany()
             .HasForeignKey(preGrading => preGrading.ProblemId)
             .OnDelete(DeleteBehavior.Cascade);

            // A problem holds every run, no two finished at one instant, so the same results can't go in twice.
            e.HasIndex(preGrading => new { preGrading.ProblemId, preGrading.FinishedAt })
             .IsUnique()
             .HasDatabaseName("ux_pre_grading_problem_id_finished_at");

            // DB-side invariants
            e.ToTable(t =>
            {
                // A scheme that says something
                t.HasCheckConstraint("ck_pre_grading_scheme_carries_text", CarriesText("scheme"));

                // A commit's full hash, which still names one commit however far the repository grows
                t.HasCheckConstraint("ck_pre_grading_git_commit_is_full_hash", "git_commit ~ '^[0-9a-f]{40}$'");
            });
        });

        #endregion PreGrading

        #region GradeProposal

        modelBuilder.Entity<GradeProposal>(e =>
        {
            // The run the proposal came out of, cascading since a proposal means nothing without its scheme.
            e.HasOne(proposal => proposal.PreGrading)
             .WithMany()
             .HasForeignKey(proposal => proposal.PreGradingId)
             .OnDelete(DeleteBehavior.Cascade);

            // The entry it is about, cascading like the grade does.
            e.HasOne(proposal => proposal.Entry)
             .WithMany()
             .HasForeignKey(proposal => proposal.EntryId)
             .OnDelete(DeleteBehavior.Cascade);

            // One proposal per solution of a run.
            e.HasIndex(proposal => new { proposal.PreGradingId, proposal.EntryId })
             .IsUnique()
             .HasDatabaseName("ux_grade_proposal_pre_grading_id_entry_id");

            // DB-side invariants
            e.ToTable(t =>
            {
                // A summary that says something
                t.HasCheckConstraint("ck_grade_proposal_summary_carries_text", CarriesText("summary"));

                // Nothing to decide is stored as null, so a blank never flags a solution
                t.HasCheckConstraint(
                    "ck_grade_proposal_needs_decision_carries_text",
                    $"needs_decision IS NULL OR {CarriesText("needs_decision")}");

                // Nothing to tell the student is stored as null too
                t.HasCheckConstraint(
                    "ck_grade_proposal_feedback_ideas_carries_text",
                    $"feedback_ideas IS NULL OR {CarriesText("feedback_ideas")}");
            });
        });

        #endregion GradeProposal

        #region GradeProposalPoint

        modelBuilder.Entity<GradeProposalPoint>(e =>
        {
            // The proposal the point belongs to, its points going with it.
            e.HasOne<GradeProposal>()
             .WithMany(proposal => proposal.Points)
             .HasForeignKey(point => point.ProposalId)
             .OnDelete(DeleteBehavior.Cascade);

            // Points read back in order, no two of a proposal's in one place.
            e.HasIndex(point => new { point.ProposalId, point.Position })
             .IsUnique()
             .HasDatabaseName("ux_grade_proposal_point_proposal_id_position");

            // DB-side invariants
            e.ToTable(t =>
            {
                // Places count from 0
                t.HasCheckConstraint("ck_grade_proposal_point_position_not_negative", "position >= 0");

                // What is missing is worth nothing, and every other point says what it is worth
                t.HasCheckConstraint(
                    "ck_grade_proposal_point_points_match_kind", "(kind = 'missing') = (points IS NULL)");

                // A point that scores is worth something, up to the ceiling a mark has
                t.HasCheckConstraint(
                    "ck_grade_proposal_point_points_in_range", $"points BETWEEN 1 AND {HostedGrade.MaxMark}");

                // A point says what it is about
                t.HasCheckConstraint("ck_grade_proposal_point_text_carries_text", CarriesText("text"));
            });
        });

        #endregion GradeProposalPoint

        #region GradeProposalPointTurn

        modelBuilder.Entity<GradeProposalPointTurn>(e =>
        {
            // A point names a message once.
            e.HasKey(link => new { link.PointId, link.TurnId });

            // The point resting on the message.
            e.HasOne<GradeProposalPoint>()
             .WithMany(point => point.Turns)
             .HasForeignKey(link => link.PointId)
             .OnDelete(DeleteBehavior.Cascade);

            // The message rested on, the link going with it.
            e.HasOne(link => link.Turn)
             .WithMany()
             .HasForeignKey(link => link.TurnId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion GradeProposalPointTurn

        #region GradeProposalRemark

        modelBuilder.Entity<GradeProposalRemark>(e =>
        {
            // The proposal the remark belongs to, its remarks going with it.
            e.HasOne<GradeProposal>()
             .WithMany(proposal => proposal.Remarks)
             .HasForeignKey(remark => remark.ProposalId)
             .OnDelete(DeleteBehavior.Cascade);

            // Who the reply was by, a column only the database fills in, always the examiner.
            const string turnRole = "TurnRole";
            e.Property<TranscriptRole>(turnRole)
             .HasComputedColumnSql("'examiner'::transcript_role", stored: true);

            // The reply remarked on, matched on who it was by too, so a remark sits only on an examiner's reply.
            e.HasOne(remark => remark.Turn)
             .WithMany()
             .HasForeignKey(nameof(GradeProposalRemark.TurnId), turnRole)
             .HasPrincipalKey(nameof(DefenseTurn.Id), nameof(DefenseTurn.Role))
             .OnDelete(DeleteBehavior.Cascade);

            // DB-side invariants
            e.ToTable(t =>
            {
                // A remark names a way the reply went wrong
                t.HasCheckConstraint("ck_grade_proposal_remark_category_is_failure", "category <> 'praise'");

                // A remark says what went wrong
                t.HasCheckConstraint("ck_grade_proposal_remark_text_carries_text", CarriesText("text"));
            });
        });

        #endregion GradeProposalRemark

        #region GradeMessageNotice

        modelBuilder.Entity<GradeMessageNotice>(e =>
        {
            // The recipient, restricted so a notice can't lose who it is owed to
            e.HasOne(notice => notice.Recipient)
             .WithMany()
             .HasForeignKey(notice => notice.RecipientId)
             .OnDelete(DeleteBehavior.Restrict);

            // The message, going with it
            e.HasOne(notice => notice.Comment)
             .WithMany()
             .HasForeignKey(notice => notice.CommentId)
             .OnDelete(DeleteBehavior.Cascade);

            // The mail carrying it, restricted since the notices are all that ties a mail to the person it went to
            e.HasOne(notice => notice.Mail)
             .WithMany()
             .HasForeignKey(notice => notice.MailId)
             .OnDelete(DeleteBehavior.Restrict);

            // Every pass of the grade message mail looks for the recipients whose unclaimed notices have gone quiet
            e.HasIndex(notice => notice.RecipientId)
             .HasFilter("\"mail_id\" IS NULL")
             .HasDatabaseName("ix_grade_message_notice_recipient_id_unclaimed");

            // The time since somebody's last mail is read through the notices it claimed
            e.HasIndex(notice => notice.MailId).HasDatabaseName("ix_grade_message_notice_mail_id");

            // An edit moves the notices of the version it replaces
            e.HasIndex(notice => notice.CommentId).HasDatabaseName("ix_grade_message_notice_comment_id");
        });

        #endregion GradeMessageNotice

        #region OutgoingMail

        modelBuilder.Entity<OutgoingMail>(e =>
        {
            // Every pass of the outbox looks for the pending mails that are due
            e.HasIndex(mail => mail.NextAttemptAt)
             .HasFilter("\"status\" = 'pending'")
             .HasDatabaseName("ix_outgoing_mail_next_attempt_at_pending");

            // DB-side invariants
            e.ToTable(t =>
            {
                // A next attempt exactly on the mails still waiting to go
                t.HasCheckConstraint(
                    "ck_outgoing_mail_next_attempt_at_when_pending",
                    "(\"status\" = 'pending') = (\"next_attempt_at\" IS NOT NULL)");

                // A sending instant exactly on the mails that went
                t.HasCheckConstraint(
                    "ck_outgoing_mail_sent_at_when_sent", "(\"status\" = 'sent') = (\"sent_at\" IS NOT NULL)");

                // The provider's id only on a mail that went
                t.HasCheckConstraint(
                    "ck_outgoing_mail_provider_id_when_sent", "\"status\" = 'sent' OR \"provider_id\" IS NULL");

                // Never a negative count of failed attempts
                t.HasCheckConstraint("ck_outgoing_mail_attempts_non_negative", "\"attempts\" >= 0");
            });
        });

        #endregion OutgoingMail

        #region ProblemDefense

        modelBuilder.Entity<ProblemDefense>(e =>
        {
            // A session defends one target, so its own id doubles as this row's key.
            e.HasKey(defense => defense.DefenseSessionId);

            // Pinned to DefenseTargetKind.Problem, which is the 1 the constraint holds.
            e.ToTable(t => t.HasCheckConstraint("ck_problem_defense_target_kind", "\"target_kind\" = 1"));

            // The session this row extends, sharing its id as this table's own key. The kind is part of that
            // foreign key, which is what DefenseTargetKind is stored for.
            e.HasOne(defense => defense.DefenseSession)
             .WithOne(session => session.ProblemTarget)
             .HasForeignKey<ProblemDefense>(defense => new { defense.DefenseSessionId, defense.TargetKind })
             .HasPrincipalKey<DefenseSession>(session => new { session.Id, session.TargetKind })
             .OnDelete(DeleteBehavior.Cascade);

            // Defenses point at their problem. Restricted, since a conversation held under an entry must outlive
            // any tidying of the archive row it was held against.
            e.HasOne(defense => defense.Problem)
             .WithMany()
             .HasForeignKey(defense => defense.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // A student's history for one problem is the list query.
            e.HasIndex(defense => defense.ProblemId)
             .HasDatabaseName("ix_problem_defense_problem_id");
        });

        #endregion ProblemDefense

        #region ProblemSelfAssessment

        modelBuilder.Entity<ProblemSelfAssessment>(e =>
        {
            // A student says one thing about one problem, so the pair is the row. Unique by construction, so
            // two simultaneous presses cannot both read no row and then both write one.
            e.HasKey(assessment => new { assessment.UserId, assessment.ProblemId });

            // Whose claim it is, cascading so deleting a user drops what they claimed.
            e.HasOne(assessment => assessment.User)
             .WithMany()
             .HasForeignKey(assessment => assessment.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // What it is about. Restricted, on the same terms as the conversations beside it: a claim made under
            // an entry must outlive any tidying of the archive row it was made against.
            e.HasOne(assessment => assessment.Problem)
             .WithMany()
             .HasForeignKey(assessment => assessment.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // The words are the whole claim, so a row holding none says nothing and should have been dropped.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_problem_self_assessment_comment_carries_text", CarriesText("comment")));
        });

        #endregion ProblemSelfAssessment

        #region Organization

        modelBuilder.Entity<Organization>(e =>
        {
            // The slug names one organization.
            e.HasIndex(organization => organization.Slug)
             .IsUnique()
             .HasDatabaseName("ux_organization_slug");

            // DB-side guards mirroring [Range]: a scale needs two scores at least, and a score one digit before the
            // point
            e.ToTable(t =>
            {
                // The beauty's top
                t.HasCheckConstraint(
                    "ck_organization_beauty_top_in_range",
                    $"\"beauty_top\" > {ProposalRating.MinScore} AND \"beauty_top\" <= {Organization.MaxTop}");

                // The difficulty's top
                t.HasCheckConstraint(
                    "ck_organization_difficulty_top_in_range",
                    $"\"difficulty_top\" > {ProposalRating.MinScore} AND \"difficulty_top\" <= {Organization.MaxTop}");
            });
        });

        #endregion Organization

        #region OrganizationMember

        modelBuilder.Entity<OrganizationMember>(e =>
        {
            // An address is on one organization's list once, so the pair is the row
            e.HasKey(member => new { member.OrganizationId, member.Email });

            // The organization whose list it is, its list going with it
            e.HasOne(member => member.Organization)
             .WithMany(organization => organization.Members)
             .HasForeignKey(member => member.OrganizationId)
             .OnDelete(DeleteBehavior.Cascade);

            // DB-side guard: an address in any other case would match no account, since accounts are matched on
            // their address lowercased
            e.ToTable(t => t.HasCheckConstraint(
                "ck_organization_member_email_lowercase", "\"email\" = lower(\"email\")"));
        });

        #endregion OrganizationMember

        #region OrganizationCategory

        modelBuilder.Entity<OrganizationCategory>(e =>
        {
            // The organization listing it, its categories going with it
            e.HasOne(category => category.Organization)
             .WithMany(organization => organization.Categories)
             .HasForeignKey(category => category.OrganizationId)
             .OnDelete(DeleteBehavior.Cascade);

            // Each category stands in its own place among its organization's
            e.HasIndex(category => new { category.OrganizationId, category.Position })
             .IsUnique()
             .HasDatabaseName("ux_organization_category_organization_id_position");

            // The name names one of the organization's categories
            e.HasIndex(category => new { category.OrganizationId, category.Name })
             .IsUnique()
             .HasDatabaseName("ux_organization_category_organization_id_name");

            // Each hosted level is at most one of the organization's categories, so a round matches one category at
            // most
            e.HasIndex(category => new { category.OrganizationId, category.HostedCategory })
             .IsUnique()
             .HasFilter("\"hosted_category\" IS NOT NULL")
             .HasDatabaseName("ux_organization_category_organization_id_hosted_category");

            // Positions count from zero
            e.ToTable(t => t.HasCheckConstraint(
                "ck_organization_category_position_non_negative", "\"position\" >= 0"));
        });

        #endregion OrganizationCategory

        #region CategoryLead

        modelBuilder.Entity<CategoryLead>(e =>
        {
            // A member leads a category once, so the three together are the row
            e.HasKey(lead => new { lead.OrganizationId, lead.Email, lead.CategoryId });

            // The member, who leads nothing once the address leaves the list, so a lead is always a member
            e.HasOne(lead => lead.Member)
             .WithMany()
             .HasForeignKey(lead => new { lead.OrganizationId, lead.Email })
             .OnDelete(DeleteBehavior.Cascade);

            // The category, matched together with the organization so it is always the member's organization's, its
            // leads going with it
            e.HasOne(lead => lead.Category)
             .WithMany()
             .HasForeignKey(lead => new { lead.OrganizationId, lead.CategoryId })
             .HasPrincipalKey(category => new { category.OrganizationId, category.Id })
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion CategoryLead

        #region Proposal

        modelBuilder.Entity<Proposal>(entity =>
        {
            // A problem is proposed once, so its own id doubles as this row's key.
            entity.HasKey(proposal => proposal.ProblemId);

            // The organization whose pool it is in. Restricted, since an organization's pool is not something a
            // delete should quietly take with it.
            entity.HasOne(proposal => proposal.Organization)
                  .WithMany()
                  .HasForeignKey(proposal => proposal.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            // The problem proposed. Restricted, since what the reviewers said about it must outlive any tidying
            // of the row it was said about.
            entity.HasOne(proposal => proposal.Problem)
                  .WithMany()
                  .HasForeignKey(proposal => proposal.ProblemId)
                  .OnDelete(DeleteBehavior.Restrict);

            // The number a reviewer quotes names one of the organization's proposals.
            entity.HasIndex(proposal => new { proposal.OrganizationId, proposal.Number })
                  .IsUnique()
                  .HasDatabaseName("ux_proposal_organization_number");

            // DB-side guard mirroring [Range]
            entity.ToTable(table => table.HasCheckConstraint("ck_proposal_number_positive", "\"number\" > 0"));
        });

        #endregion Proposal

        #region ProposalComment

        modelBuilder.Entity<ProposalComment>(entity =>
        {
            // The proposal and the comment name the link
            entity.HasKey(link => new { link.ProposalId, link.CommentId });

            // The proposal discussed, going with it
            entity.HasOne(link => link.Proposal)
                  .WithMany(proposal => proposal.Comments)
                  .HasForeignKey(link => link.ProposalId)
                  .OnDelete(DeleteBehavior.Cascade);

            // The comment, going with it
            entity.HasOne(link => link.Comment)
                  .WithMany()
                  .HasForeignKey(link => link.CommentId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Each comment belongs to at most one proposal
            entity.HasIndex(link => link.CommentId).IsUnique().HasDatabaseName("ux_proposal_comment_comment_id");
        });

        #endregion ProposalComment

        #region ProposalRating

        modelBuilder.Entity<ProposalRating>(e =>
        {
            // A reviewer holds one rating per proposal, so the pair is the row
            e.HasKey(rating => new { rating.ProposalId, rating.UserId });

            // The proposal rated, its ratings going with it
            e.HasOne(rating => rating.Proposal)
             .WithMany(proposal => proposal.Ratings)
             .HasForeignKey(rating => rating.ProposalId)
             .OnDelete(DeleteBehavior.Cascade);

            // The reviewer, whose ratings go with their account
            e.HasOne(rating => rating.User)
             .WithMany()
             .HasForeignKey(rating => rating.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // The proposal once more, matched together with the organization so the row's organization is always the
            // proposal's
            e.HasOne<Proposal>()
             .WithMany()
             .HasForeignKey(rating => new { rating.ProposalId, rating.OrganizationId })
             .HasPrincipalKey(proposal => new { proposal.ProblemId, proposal.OrganizationId })
             .OnDelete(DeleteBehavior.Cascade);

            // The organization, matched on its beauty top too, so the row's copy of the top is the organization's
            // own and the check below can read it. The migration adds ON UPDATE CASCADE, which EF can't model, so a
            // changed top carries over to the rows.
            e.HasOne<Organization>()
             .WithMany()
             .HasForeignKey(rating => new { rating.OrganizationId, rating.BeautyTop })
             .HasPrincipalKey(organization => new { organization.Id, organization.BeautyTop })
             .OnDelete(DeleteBehavior.Cascade);

            // Scores below 10 in tenths need one digit either side of the point
            e.Property(rating => rating.Beauty).HasPrecision(2, 1);

            // DB-side guard: a beauty on its organization's scale, when there is one
            e.ToTable(t => t.HasCheckConstraint(
                "ck_proposal_rating_beauty_in_range",
                $"\"beauty\" BETWEEN {ProposalRating.MinScore} AND \"beauty_top\""));
        });

        #endregion ProposalRating

        #region ProposalRatingDifficulty

        modelBuilder.Entity<ProposalRatingDifficulty>(e =>
        {
            // The rating the score belongs to, its difficulties going with it
            e.HasOne<ProposalRating>()
             .WithMany(rating => rating.Difficulties)
             .HasForeignKey(difficulty => new { difficulty.ProposalId, difficulty.UserId })
             .OnDelete(DeleteBehavior.Cascade);

            // The proposal, matched together with the organization so the organization is always the proposal's
            e.HasOne<Proposal>()
             .WithMany()
             .HasForeignKey(difficulty => new { difficulty.ProposalId, difficulty.OrganizationId })
             .HasPrincipalKey(proposal => new { proposal.ProblemId, proposal.OrganizationId })
             .OnDelete(DeleteBehavior.Cascade);

            // The category, matched together with the organization so it is always the proposal's organization's,
            // the scores on its scale going with it. A score naming no category matches none.
            e.HasOne(difficulty => difficulty.Category)
             .WithMany()
             .HasForeignKey(difficulty => new { difficulty.OrganizationId, difficulty.CategoryId })
             .HasPrincipalKey(category => new { category.OrganizationId, category.Id })
             .OnDelete(DeleteBehavior.Cascade);

            // The name of the row's flag, the same as the organization's setting the flag is matched to
            const string ratesDifficultyPerCategory = nameof(Organization.RatesDifficultyPerCategory);

            // The row's flag: whether it names a category, a column only the database fills in
            e.Property<bool>(ratesDifficultyPerCategory)
             .HasComputedColumnSql("category_id IS NOT NULL", stored: true);

            // The organization, matched on the row's flag too, so a score names a category exactly when its
            // organization rates one difficulty per category, and an organization holding scores can't switch
            e.HasOne<Organization>()
             .WithMany()
             .HasForeignKey(nameof(ProposalRatingDifficulty.OrganizationId), ratesDifficultyPerCategory)
             .HasPrincipalKey(organization => new { organization.Id, organization.RatesDifficultyPerCategory })
             .OnDelete(DeleteBehavior.Cascade);

            // The organization once more, matched on its difficulty top, so the row's copy of the top is the
            // organization's own and the check below can read it. The migration adds ON UPDATE CASCADE, which EF
            // can't model, so a changed top carries over to the rows.
            e.HasOne<Organization>()
             .WithMany()
             .HasForeignKey(difficulty => new { difficulty.OrganizationId, difficulty.DifficultyTop })
             .HasPrincipalKey(organization => new { organization.Id, organization.DifficultyTop })
             .OnDelete(DeleteBehavior.Cascade);

            // A rating gives each scale one score, the scale naming no category included
            e.HasIndex(difficulty => new { difficulty.ProposalId, difficulty.UserId, difficulty.CategoryId })
             .IsUnique()
             .AreNullsDistinct(false)
             .HasDatabaseName("ux_proposal_rating_difficulty_proposal_id_user_id_category_id");

            // Scores below 10 in tenths need one digit either side of the point
            e.Property(difficulty => difficulty.Score).HasPrecision(2, 1);

            // DB-side guard: a score on its organization's scale
            e.ToTable(t => t.HasCheckConstraint(
                "ck_proposal_rating_difficulty_score_in_range",
                $"\"score\" BETWEEN {ProposalRating.MinScore} AND \"difficulty_top\""));
        });

        #endregion ProposalRatingDifficulty

        #region ProposalRecommendation

        modelBuilder.Entity<ProposalRecommendation>(e =>
        {
            // A proposal is recommended for a category once, so the pair is the row
            e.HasKey(recommendation => new { recommendation.ProposalId, recommendation.CategoryId });

            // The proposal recommended, its recommendations going with it
            e.HasOne(recommendation => recommendation.Proposal)
             .WithMany(proposal => proposal.Recommendations)
             .HasForeignKey(recommendation => recommendation.ProposalId)
             .OnDelete(DeleteBehavior.Cascade);

            // The category, the recommendations for it going with it
            e.HasOne(recommendation => recommendation.Category)
             .WithMany()
             .HasForeignKey(recommendation => recommendation.CategoryId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion ProposalRecommendation

        #region ProposalPaperRecommendation

        modelBuilder.Entity<ProposalPaperRecommendation>(e =>
        {
            // A proposal is recommended for a paper once, so the pair is the row
            e.HasKey(recommendation => new { recommendation.ProposalId, recommendation.PaperId });

            // The proposal recommended, its recommendations going with it
            e.HasOne(recommendation => recommendation.Proposal)
             .WithMany(proposal => proposal.PaperRecommendations)
             .HasForeignKey(recommendation => recommendation.ProposalId)
             .OnDelete(DeleteBehavior.Cascade);

            // The paper, the recommendations for it going with it
            e.HasOne(recommendation => recommendation.Paper)
             .WithMany()
             .HasForeignKey(recommendation => recommendation.PaperId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion ProposalPaperRecommendation

        #region SelectionBoard

        modelBuilder.Entity<SelectionBoard>(entity =>
        {
            // The organization picking its papers. Restricted, since an organization's boards are not something a
            // delete should quietly take with it.
            entity.HasOne(board => board.Organization)
                  .WithMany()
                  .HasForeignKey(board => board.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            // The group it picks papers for. Restricted: a group a board picks papers for is not something a
            // delete should quietly take the board with.
            entity.HasOne(board => board.HostedGroup)
                  .WithMany()
                  .HasForeignKey(board => board.HostedGroupId)
                  .OnDelete(DeleteBehavior.Restrict);

            // One board per group, since a group's rounds are filled from one board's papers and a finalized board
            // reads its slots off them.
            entity.HasIndex(board => board.HostedGroupId)
                  .IsUnique()
                  .HasDatabaseName("ux_selection_board_hosted_group_id");

            // A board is finalized into its group, so a finalized board always picks for one.
            entity.ToTable(table => table.HasCheckConstraint(
                "ck_selection_board_finalized_has_group",
                "NOT \"is_finalized\" OR \"hosted_group_id\" IS NOT NULL"));
        });

        #endregion SelectionBoard

        #region SelectionPaper

        modelBuilder.Entity<SelectionPaper>(entity =>
        {
            // The board holding it, cascading so deleting the board drops its papers.
            entity.HasOne(paper => paper.Board)
                  .WithMany(board => board.Papers)
                  .HasForeignKey(paper => paper.BoardId)
                  .OnDelete(DeleteBehavior.Cascade);

            // The category it fills. Restricted, since a category papers fill is not something a delete should
            // quietly take off them.
            entity.HasOne(paper => paper.Category)
                  .WithMany()
                  .HasForeignKey(paper => paper.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Each paper stands in its own place on the board.
            entity.HasIndex(paper => new { paper.BoardId, paper.Position })
                  .IsUnique()
                  .HasDatabaseName("ux_selection_paper_board_id_position");

            // DB-side guards: positions count from zero, and the slot count mirrors [Range]
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("ck_selection_paper_position_non_negative", "\"position\" >= 0");
                table.HasCheckConstraint("ck_selection_paper_slot_count_positive", "\"slot_count\" > 0");
            });
        });

        #endregion SelectionPaper

        #region SelectionPaperComment

        modelBuilder.Entity<SelectionPaperComment>(entity =>
        {
            // The paper and the comment name the link
            entity.HasKey(link => new { link.PaperId, link.CommentId });

            // The paper discussed, going with it
            entity.HasOne(link => link.Paper)
                  .WithMany(paper => paper.Comments)
                  .HasForeignKey(link => link.PaperId)
                  .OnDelete(DeleteBehavior.Cascade);

            // The comment, going with it
            entity.HasOne(link => link.Comment)
                  .WithMany()
                  .HasForeignKey(link => link.CommentId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Each comment belongs to at most one paper
            entity.HasIndex(link => link.CommentId)
                  .IsUnique()
                  .HasDatabaseName("ux_selection_paper_comment_comment_id");
        });

        #endregion SelectionPaperComment

        #region SelectionSlot

        modelBuilder.Entity<SelectionSlot>(entity =>
        {
            // A slot holds one problem, so the paper and the position name the row.
            entity.HasKey(slot => new { slot.PaperId, slot.Position });

            // The paper holding it, cascading so deleting the paper empties its slots.
            entity.HasOne(slot => slot.Paper)
                  .WithMany(paper => paper.Slots)
                  .HasForeignKey(slot => slot.PaperId)
                  .OnDelete(DeleteBehavior.Cascade);

            // The proposal standing in it, cascading so a proposal gone for good leaves no slot behind.
            entity.HasOne(slot => slot.Proposal)
                  .WithMany()
                  .HasForeignKey(slot => slot.ProblemId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Every slot a problem stands in, which a problem leaving the pool empties.
            entity.HasIndex(slot => slot.ProblemId).HasDatabaseName("ix_selection_slot_problem_id");

            // Positions count from zero.
            entity.ToTable(table => table.HasCheckConstraint(
                "ck_selection_slot_position_non_negative", "\"position\" >= 0"));
        });

        #endregion SelectionSlot

        #region NewsArticle

        modelBuilder.Entity<NewsArticle>(e =>
        {
            e.HasIndex(n => n.ContentId).IsUnique().HasDatabaseName("ux_news_article_content_id");
        });

        #endregion NewsArticle

        #region UserProblemList

        modelBuilder.Entity<UserProblemList>(e =>
        {
            // Foreign key to User with cascade delete
            e.HasOne(l => l.User)
             .WithMany()
             .HasForeignKey(l => l.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // Relationship to items
            e.HasMany(l => l.Items)
             .WithOne(i => i.List)
             .HasForeignKey(i => i.ListId)
             .OnDelete(DeleteBehavior.Cascade);

            // Index on UserId for efficient lookup of all lists by a user
            e.HasIndex(l => l.UserId).HasDatabaseName("ix_user_problem_list_user_id");

            // Unique index on ContentId for external-facing lookups
            e.HasIndex(l => l.ContentId).IsUnique().HasDatabaseName("ux_user_problem_list_content_id");

            // DB-side guard for positive sort order
            e.ToTable(t => t.HasCheckConstraint("ck_user_problem_list_sort_order_positive", "\"sort_order\" > 0"));
        });

        #endregion UserProblemList

        #region UserProblemListItem

        modelBuilder.Entity<UserProblemListItem>(e =>
        {
            // Composite primary key: a problem can only appear once per list
            e.HasKey(i => new { i.ListId, i.ProblemId });

            // Foreign key to UserProblemList with cascade delete
            e.HasOne(i => i.List)
             .WithMany(l => l.Items)
             .HasForeignKey(i => i.ListId)
             .OnDelete(DeleteBehavior.Cascade);

            // Foreign key to Problem with restrict delete (don't lose list data if problem is removed)
            e.HasOne(i => i.Problem)
             .WithMany(p => p.UserProblemListItems)
             .HasForeignKey(i => i.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // Index on ProblemId for efficient lookup of all lists containing a problem
            e.HasIndex(i => i.ProblemId).HasDatabaseName("ix_user_problem_list_item_problem_id");
        });

        #endregion UserProblemListItem

        #region DefenseSession

        modelBuilder.Entity<DefenseSession>(e =>
        {
            // The examiner-settings snapshot is a freeform reference blob, stored as jsonb so it stays queryable.
            e.Property(session => session.ExaminerConfig)
             .HasColumnType("jsonb");

            // Owner of the conversation, cascading so deleting a user drops their sessions.
            e.HasOne(session => session.User)
             .WithMany()
             .HasForeignKey(session => session.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            // Turns belong to the session, cascading so deleting a session drops its turns.
            e.HasMany(session => session.Turns)
             .WithOne(turn => turn.Session)
             .HasForeignKey(turn => turn.SessionId)
             .OnDelete(DeleteBehavior.Cascade);

            // Every list query starts from the owner.
            e.HasIndex(session => session.UserId).HasDatabaseName("ix_defense_session_user_id");

            // What each target table points at the session by. Redundant against the primary key on its own, and
            // there so a target row has to agree with the session about which kind of target it is.
            e.HasAlternateKey(session => new { session.Id, session.TargetKind })
             .HasName("ak_defense_session_id_target_kind");
        });

        #endregion DefenseSession

        #region DefenseTurn

        modelBuilder.Entity<DefenseTurn>(e =>
        {
            // The turn's id with who spoke it, a key a row points at to say which side's turn it may sit on. EF then
            // refuses to change a tracked turn's role.
            e.HasAlternateKey(turn => new { turn.Id, turn.Role })
             .HasName("ak_defense_turn_id_role");

            // Turns read back in their explicit conversation order; unique so racing turns can't corrupt it.
            e.HasIndex(turn => new { turn.SessionId, turn.Sequence })
             .IsUnique()
             .HasDatabaseName("ix_defense_turn_session_id_sequence");

            // Only a student can ask for a hint, so the examiner's turns are never hint clicks
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_turn_hint_click_is_candidate", "\"is_hint_click\" = false OR \"role\" = 'candidate'"));
        });

        #endregion DefenseTurn

        #region DefenseTurnAttempt

        modelBuilder.Entity<DefenseTurnAttempt>(e =>
        {
            // The conversation the draft was made in, cascading so deleting a session drops what it tried.
            e.HasOne(attempt => attempt.Session)
             .WithMany()
             .HasForeignKey(attempt => attempt.SessionId)
             .OnDelete(DeleteBehavior.Cascade);

            // The turn the draft was made for, cascading so a rewind past that turn takes its drafts too. The
            // conversation rides in the key, so the turn has to be one of that conversation's own.
            e.HasOne(attempt => attempt.Turn)
             .WithMany(turn => turn.Attempts)
             .HasPrincipalKey(turn => new { turn.SessionId, turn.Id })
             .HasForeignKey(attempt => new { attempt.SessionId, attempt.TurnId })
             .OnDelete(DeleteBehavior.Cascade);

            // Calls belong to the draft that made them, cascading so dropping a draft drops its calls.
            e.HasMany(attempt => attempt.Calls)
             .WithOne(call => call.Attempt)
             .HasForeignKey(call => call.AttemptId)
             .OnDelete(DeleteBehavior.Cascade);

            // Drafts read back in the order they were made; unique so a turn can't record two at one index.
            e.HasIndex(attempt => new { attempt.TurnId, attempt.AttemptIndex })
             .IsUnique()
             .HasDatabaseName("ux_defense_turn_attempt_turn_id_attempt_index");
        });

        #endregion DefenseTurnAttempt

        #region DefenseSpend

        modelBuilder.Entity<DefenseSpend>(e =>
        {
            // The per-user spend query sums cost over a user's rows since UTC midnight.
            e.HasIndex(spend => new { spend.UserId, spend.CreatedAt })
             .HasDatabaseName("ix_defense_spend_user_id_created_at");

            // Only a turn's reply is ever redrafted, so a photo reading's row carries no revisions.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_spend_reading_has_no_revisions", "\"photo_id\" IS NULL OR \"revisions\" = 0"));
        });

        #endregion DefenseSpend

        #region DefensePhoto

        modelBuilder.Entity<DefensePhoto>(e =>
        {
            // The student who sent the photo in, restricted so a photo can't lose the student it belongs to.
            e.HasOne(photo => photo.User)
             .WithMany()
             .HasForeignKey(photo => photo.UserId)
             .OnDelete(DeleteBehavior.Restrict);

            // The drawings cut out of the photo, cascading so dropping a photo drops its crops.
            e.HasMany(photo => photo.Crops)
             .WithOne(crop => crop.Photo)
             .HasForeignKey(crop => crop.PhotoId)
             .OnDelete(DeleteBehavior.Cascade);

            // The message the photo went out with. A rewind or a deleted conversation frees the photo before it
            // drops the message, clearing its place too, so nobody is shown it any more and it can go out again.
            // Any other way of dropping the message falls back on this null, which leaves the photo's old place set.
            e.HasOne(photo => photo.Turn)
             .WithMany(turn => turn.Photos)
             .HasForeignKey(photo => photo.TurnId)
             .OnDelete(DeleteBehavior.SetNull);

            // A message's photos in page order, unique so two can't share a place.
            e.HasIndex(photo => new { photo.TurnId, photo.Position })
             .IsUnique()
             .HasDatabaseName("ux_defense_photo_turn_id_position");
        });

        #endregion DefensePhoto

        #region DefensePhotoCrop

        modelBuilder.Entity<DefensePhotoCrop>(e =>
        {
            // A photo's crops in the reading's order, unique so two can't share a place.
            e.HasIndex(crop => new { crop.PhotoId, crop.Position })
             .IsUnique()
             .HasDatabaseName("ux_defense_photo_crop_photo_id_position");
        });

        #endregion DefensePhotoCrop

        #region DefensePhotoHandoff

        modelBuilder.Entity<DefensePhotoHandoff>(e =>
        {
            // A student has one handoff, so their id doubles as its key.
            e.HasKey(handoff => handoff.UserId);

            // The student whose photos the code sends, restricted as a photo's student is.
            e.HasOne(handoff => handoff.User)
             .WithOne()
             .HasForeignKey<DefensePhotoHandoff>(handoff => handoff.UserId)
             .OnDelete(DeleteBehavior.Restrict);

            // The handout environment photos go to now, restricted where a session's cascades, so nothing drops the
            // row a take locks.
            e.HasOne(handoff => handoff.HandoutEnvironment)
             .WithMany()
             .HasForeignKey(handoff => handoff.HandoutEnvironmentId)
             .OnDelete(DeleteBehavior.Restrict);

            // The problem photos go to now, restricted as a session's is.
            e.HasOne(handoff => handoff.Problem)
             .WithMany()
             .HasForeignKey(handoff => handoff.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // A phone finds the handoff by its code alone, unique so one code sends one student's photos.
            e.HasIndex(handoff => handoff.Code)
             .IsUnique()
             .HasDatabaseName("ux_defense_photo_handoff_code");

            // Photos go to exactly one problem: a handout environment or one from the taxonomy.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_photo_handoff_one_target",
                "num_nonnulls(\"handout_environment_id\", \"problem_id\") = 1"));
        });

        #endregion DefensePhotoHandoff

        #region DefensePhotoHandoffPage

        modelBuilder.Entity<DefensePhotoHandoffPage>(e =>
        {
            // A photo is sent once, so its id doubles as the page's key.
            e.HasKey(page => page.PhotoId);

            // The photo, cascading so dropping a photo drops what said where it was sent.
            e.HasOne(page => page.Photo)
             .WithOne()
             .HasForeignKey<DefensePhotoHandoffPage>(page => page.PhotoId)
             .OnDelete(DeleteBehavior.Cascade);

            // The handout environment the page went to, cascading as a session's target does.
            e.HasOne(page => page.HandoutEnvironment)
             .WithMany()
             .HasForeignKey(page => page.HandoutEnvironmentId)
             .OnDelete(DeleteBehavior.Cascade);

            // The problem the page went to, restricted as a session's target is.
            e.HasOne(page => page.Problem)
             .WithMany()
             .HasForeignKey(page => page.ProblemId)
             .OnDelete(DeleteBehavior.Restrict);

            // A page went to exactly one problem: a handout environment or one from the taxonomy.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_photo_handoff_page_one_target",
                "num_nonnulls(\"handout_environment_id\", \"problem_id\") = 1"));
        });

        #endregion DefensePhotoHandoffPage

        #region DefenseTurnReport

        modelBuilder.Entity<DefenseTurnReport>(e =>
        {
            // The reported conversation, cascading so deleting a session drops what was said about it.
            e.HasOne(report => report.Session)
             .WithMany(session => session.Reports)
             .HasForeignKey(report => report.SessionId)
             .OnDelete(DeleteBehavior.Cascade);

            // The reported reply, one report to a reply, cascading so a rewind past it takes the report too. The
            // conversation rides in the key, so the reply has to be one of that conversation's own.
            e.HasOne(report => report.Turn)
             .WithOne()
             .HasPrincipalKey<DefenseTurn>(turn => new { turn.SessionId, turn.Id })
             .HasForeignKey<DefenseTurnReport>(report => new { report.SessionId, report.TurnId })
             .OnDelete(DeleteBehavior.Cascade);

            // The pair the reply is held to, which reading a session's reports starts from as well.
            e.HasIndex(report => new { report.SessionId, report.TurnId })
             .IsUnique()
             .HasDatabaseName("ux_defense_turn_report_session_id_turn_id");

            // One report per reply site-wide, which is also the conflict target a revised report is written on.
            e.HasIndex(report => report.TurnId)
             .IsUnique()
             .HasDatabaseName("ux_defense_turn_report_turn_id");

            // A report naming nothing is an empty row, not a quiet one.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_turn_report_categories_not_empty", "cardinality(categories) > 0"));

            // Praise says the reply did well, so a report naming it names no way the reply went wrong.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_turn_report_praise_alone",
                "NOT ('praise' = ANY(categories)) OR cardinality(categories) = 1"));

            // Blaming something off the list says nothing on its own, so it comes with the student's account
            // of what happened.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_turn_report_other_needs_comment",
                $"NOT ('other' = ANY(categories)) OR {CarriesText("comment")}"));
        });

        #endregion DefenseTurnReport

        #region DefenseSessionFeedback

        modelBuilder.Entity<DefenseSessionFeedback>(e =>
        {
            // A session is answered for at most once, so its own id doubles as this row's key.
            e.HasKey(feedback => feedback.SessionId);

            // The session this answers for, cascading so deleting it drops the answer with it.
            e.HasOne(feedback => feedback.Session)
             .WithOne(session => session.Feedback)
             .HasForeignKey<DefenseSessionFeedback>(feedback => feedback.SessionId)
             .OnDelete(DeleteBehavior.Cascade);

            // Landing off the list says nothing on its own, so it comes with the student's account of where the
            // conversation went instead.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_defense_session_feedback_something_else_needs_comment",
                $"outcome <> 'something_else' OR {CarriesText("comment")}"));
        });

        #endregion DefenseSessionFeedback

        #region AdminNote

        modelBuilder.Entity<AdminNote>(entity =>
        {
            // Who wrote it, restricted so a finding can't lose the reviewer standing behind it.
            entity.HasOne(note => note.Author)
                  .WithMany()
                  .HasForeignKey(note => note.AuthorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // The reviewed conversation, cascading so deleting it drops what was written about it.
            entity.HasOne(note => note.Session)
                  .WithMany()
                  .HasForeignKey(note => note.SessionId)
                  .OnDelete(DeleteBehavior.Cascade);

            // The reply it is against, cascading so a rewind past that reply takes the note too. The conversation
            // rides in the key, so the reply has to be one of that conversation's own; a note against the whole
            // conversation names no reply and skips the check entirely.
            entity.HasOne(note => note.Turn)
                  .WithMany()
                  .HasPrincipalKey(turn => new { turn.SessionId, turn.Id })
                  .HasForeignKey(note => new { note.SessionId, note.TurnId })
                  .OnDelete(DeleteBehavior.Cascade);

            // The feed reads newest first across every conversation.
            entity.HasIndex(note => note.CreatedAt).HasDatabaseName("ix_admin_note_created_at");

            // Everything one reviewer has written.
            entity.HasIndex(note => note.AuthorId).HasDatabaseName("ix_admin_note_author_id");

            entity.ToTable(table =>
            {
                // A note carrying no text is an empty row, not a quiet one.
                table.HasCheckConstraint("ck_admin_note_content_not_blank", CarriesText("content"));

                // Praise holds nothing to fix, so it is never settled.
                table.HasCheckConstraint(
                    "ck_admin_note_praise_never_resolved",
                    "\"category\" IS DISTINCT FROM 'praise' OR \"resolved_at\" IS NULL");
            });
        });

        #endregion AdminNote

        #region AdminSessionReview

        modelBuilder.Entity<AdminSessionReview>(entity =>
        {
            // A conversation is read once per reviewer, so it takes both to name a stamp.
            entity.HasKey(review => new { review.SessionId, review.ReviewerId });

            // The conversation that was read, cascading so deleting it drops the stamps with it.
            entity.HasOne(review => review.Session)
                  .WithMany()
                  .HasForeignKey(review => review.SessionId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Who read it, cascading because where a reviewer got to is bookkeeping that means nothing without them.
            entity.HasOne(review => review.Reviewer)
                  .WithMany()
                  .HasForeignKey(review => review.ReviewerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        #endregion AdminSessionReview
    }

    #endregion OnModelCreating
}

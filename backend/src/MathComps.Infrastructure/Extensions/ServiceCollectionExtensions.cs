using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.Http.Headers;
using Clerk.BackendAPI;
using MathComps.Domain.Contracts.Comments;
using MathComps.Domain.Contracts.Competitions;
using MathComps.Domain.Contracts.Defense;
using MathComps.Domain.EfCoreEntities;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.BulkImport;
using MathComps.Infrastructure.Services.Admin;
using MathComps.Infrastructure.Services.Ai;
using MathComps.Infrastructure.Services.Ai.Retirement;
using MathComps.Infrastructure.Services.Clerk;
using MathComps.Infrastructure.Services.Comments;
using MathComps.Infrastructure.Services.Comments.Kinds;
using MathComps.Infrastructure.Services.Competitions;
using MathComps.Infrastructure.Services.ConversationReview;
using MathComps.Infrastructure.Services.Defense;
using MathComps.Infrastructure.Services.Defense.Content;
using MathComps.Infrastructure.Services.Defense.Engine;
using MathComps.Infrastructure.Services.EditorUploads;
using MathComps.Infrastructure.Services.GradeMessages;
using MathComps.Infrastructure.Services.Localization;
using MathComps.Infrastructure.Services.Mail;
using MathComps.Infrastructure.Services.Organizations;
using MathComps.Infrastructure.Services.Photos;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Infrastructure.Services.Problems;
using MathComps.Infrastructure.Services.ResultsMails;
using MathComps.Infrastructure.Services.Selection;
using MathComps.Infrastructure.Services.Users;
using MathComps.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Options;
using MathComps.Domain.Tagging;
using MathComps.Domain.Localization;
using OpenAI;

namespace MathComps.Infrastructure.Extensions;

/// <summary>
/// Registers the infrastructure layer's services into the DI container. Each feature lives in its own focused
/// <c>Add*</c> method that co-locates its options with the services that consume them, so a caller registers just
/// the slices it resolves.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Configures MathCompsDbContext with PostgreSQL using DbContextFactory.
    /// </summary>
    /// <param name="services">The service collection to add the DbContext to.</param>
    /// <param name="configuration">The application configuration containing connection string.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddMathCompsDbContext(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Grab the connection string from the configuration
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        // Important to have it
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Missing connection string 'ConnectionStrings:DefaultConnection'. Provide via user secrets for "
                + "development or environment variable 'ConnectionStrings__DefaultConnection' in production.");

        // Add Npgsql with all mapped enums using DbContextFactory
        // (see https://www.npgsql.org/efcore/mapping/enum.html?tabs=with-connection-string%2Cwith-datasource)
        services.AddDbContextFactory<MathCompsDbContext>(options =>
            options.UseNpgsql(connectionString,
                npgsqlOptions => npgsqlOptions
                    .MapEnum<TagType>("tag_type")
                    .MapEnum<DocumentType>("document_type")
                    .MapEnum<Language>("language")
                    .MapEnum<CommentStatus>("comment_status")
                    .MapEnum<CommentReactionKind>("comment_reaction_kind")
                    .MapEnum<CommentTargetType>("comment_target_type")
                    .MapEnum<TranscriptRole>("transcript_role")
                    .MapEnum<DefenseReportCategory>("defense_report_category")
                    .MapEnum<DefenseOutcome>("defense_outcome")
                    .MapEnum<ExaminerStep>("examiner_step")
                    .MapEnum<ProposalArea>("proposal_area")
                    .MapEnum<HostedCompetitionCategory>("hosted_competition_category")
                    .MapEnum<OutgoingMailStatus>("outgoing_mail_status")
                    .MapEnum<ModelRunOutput>("model_run_output")
                    .MapEnum<GradeProposalPointKind>("grade_proposal_point_kind")
            )
        );

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the taxonomy source, a singleton that reads the competition taxonomy afresh on each call. It
    /// expects the DbContext from <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the localization service to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddLocalization(this IServiceCollection services)
    {
        // The options for localization
        services.AddOptions<LocalizationOptions>()
            .BindConfiguration(LocalizationOptions.ConfigurationSectionName);

        // The taxonomy source, a singleton that reads on each call
        services.TryAddSingleton<IMetadataLocalizationService, MetadataLocalizationService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the bounds every paged read cuts its page by, which is what keeps one request from asking for a
    /// whole table. Registered on its own because several features page and each of them needs the same bounds.
    /// </summary>
    /// <param name="services">The service collection to add the pagination options to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPaginationOptions(this IServiceCollection services)
    {
        // The options for pagination, checked at startup so a bad bound fails fast
        services.AddOptions<PaginationOptions>()
            .BindConfiguration(PaginationOptions.ConfigurationSectionName)
            .Validate(
                options => options.DefaultPageSize > 0,
                $"{nameof(PaginationOptions.DefaultPageSize)} must be > 0.")
            .Validate(options => options.MaxPageSize > 0, $"{nameof(PaginationOptions.MaxPageSize)} must be > 0.")
            .Validate(
                options => options.MaxPageNumber > 0,
                $"{nameof(PaginationOptions.MaxPageNumber)} must be > 0.")
            // A default the server itself couldn't ask for is a contradiction between the two bounds
            .Validate(
                options => options.DefaultPageSize <= options.MaxPageSize,
                $"{nameof(PaginationOptions.DefaultPageSize)} must be <= "
                + $"{nameof(PaginationOptions.MaxPageSize)}.")
            // The furthest page these bounds allow still has to land on an offset a skip can hold, which is the
            // whole reason a page number is bounded at all. Worked out in long so the check itself can't be the
            // thing that overflows.
            .Validate(
                options => ((long)options.MaxPageNumber - 1) * options.MaxPageSize <= int.MaxValue,
                $"({nameof(PaginationOptions.MaxPageNumber)} - 1) * {nameof(PaginationOptions.MaxPageSize)} "
                + $"must be <= {int.MaxValue}.")
            .ValidateOnStart();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the problem catalog query services — filtering, lookup and images — plus the pagination and
    /// similarity options the filter reads. Pulls in <see cref="AddLocalization"/> since the filter reads the taxonomy
    /// registry. Expects the DbContext from <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the problem services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddProblemServices(this IServiceCollection services)
    {
        // The filter cuts its page by the server's bounds
        services.AddPaginationOptions();

        // The options for similarity, checked at startup so bad thresholds fail fast
        services.AddOptions<SimilarityOptions>()
            .BindConfiguration(SimilarityOptions.ConfigurationSectionName)
            .Validate(
                options => options.MaxSimilarProblems >= 0,
                $"{nameof(SimilarityOptions.MaxSimilarProblems)} must be >= 0.")
            .Validate(
                options => options.MinSimilarityScore is >= 0 and <= 1,
                $"{nameof(SimilarityOptions.MinSimilarityScore)} must be between 0 and 1.")
            .ValidateOnStart();

        // The problem filter reads the taxonomy registry, so bring it along
        services.AddLocalization();

        // Problem catalog DB services
        services.TryAddScoped<IProblemFilterService, ProblemFilterService>();
        services.TryAddScoped<IProblemLookupService, ProblemLookupService>();

        // The filter checks the caller can read a list it narrows to, so bring the list service along
        services.TryAddScoped<IUserListService, UserListService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers what reads the organizations' lists of members. Expects the DbContext from
    /// <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the membership reader to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddOrganizationMembers(this IServiceCollection services)
    {
        // The membership reader.
        services.TryAddScoped<IOrganizationMemberService, OrganizationMemberService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers what reads a graded group's solutions, with the membership reader it asks who prepares the
    /// competitions. Expects the DbContext from <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the reader to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminSolutions(this IServiceCollection services)
    {
        // Who prepares the competitions, whose entries nobody grades.
        services.AddOrganizationMembers();

        // The reader itself.
        services.TryAddScoped<IAdminSolutionService, AdminSolutionService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the user account services — the user manager, the user's saved problems and lists, and comments.
    /// Pulls in <see cref="AddClerkApi"/> since the user manager reads upstream users through the Clerk client, and
    /// <see cref="AddStorage"/> for the files a comment names. Expects the DbContext from
    /// <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the user services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddUserServices(this IServiceCollection services)
    {
        // The user manager reads upstream users through the Clerk client, so bring it along
        services.AddClerkApi();

        // The organizations an account's address puts it in, which open the selection's threads to it and decide
        // whether anybody grades its runs.
        services.AddOrganizationMembers();

        // User account DB services
        services.TryAddScoped<IUserManager, UserManager>();
        services.TryAddScoped<IUserProblemService, UserProblemService>();
        services.TryAddScoped<IUserListService, UserListService>();

        // Comments, with one kind of thread per target type deciding who reaches its threads
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, ProblemThreadKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, HandoutThreadKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, NewsThreadKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, HostedGradeThreadKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, ProposalThreadKind>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ICommentThreadKind, SelectionPaperThreadKind>());
        services.TryAddScoped<ICommentService, CommentService>();
        services.TryAddScoped<ICommentSeenService, CommentSeenService>();

        // The private bucket the files uploaded into a comment sit in
        services.AddStorage();

        // The settings bounding the files uploaded into a comment and the links to them
        services.AddOptions<EditorUploadSettings>()
            .BindConfiguration(EditorUploadSettings.SectionName)
            .ValidateDataAnnotations();

        // The files uploaded into a comment
        services.TryAddSingleton<EditorUploadService>();

        // Exposed as the uploads people make and the links a comment's read hands out, one instance behind each
        services.TryAddSingleton<IEditorUploadService>(provider => provider.GetRequiredService<EditorUploadService>());
        services.TryAddSingleton<IEditorUploadLinks>(provider => provider.GetRequiredService<EditorUploadService>());

        // The list service resolves problem slugs, so make sure the lookup is available
        services.TryAddScoped<IProblemLookupService, ProblemLookupService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the Clerk backend API client and its settings — the client used to read upstream users from Clerk.
    /// </summary>
    /// <param name="services">The service collection to add the Clerk client to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddClerkApi(this IServiceCollection services)
    {
        // Clerk settings
        services.AddOptions<ClerkSettings>()
            .BindConfiguration(ClerkSettings.SectionName);

        // Clerk API Client
        services.TryAddScoped(serviceProvider =>
        {
            // Parse out the secret key
            var secretKey = serviceProvider.GetRequiredService<IOptions<ClerkSettings>>().Value.SecretKey;

            // Make sure the key is fine
            if (string.IsNullOrWhiteSpace(secretKey))
                throw new InvalidOperationException("Clerk secret key is required.");

            // Return the Clerk API client
            return new ClerkBackendApi(bearerAuth: secretKey);
        });

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the Clerk webhook handler that syncs incoming user events into the database, and requires the webhook
    /// secret it verifies signatures with. Kept out of <see cref="AddClerkApi"/> so resolving the Clerk client doesn't
    /// force a webhook secret; depends on the user manager from <see cref="AddUserServices"/>.
    /// </summary>
    /// <param name="services">The service collection to add the webhook handler to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddClerkWebhook(this IServiceCollection services)
    {
        // The handler verifies incoming signatures with this secret, so require it
        services.AddOptions<ClerkSettings>()
            .BindConfiguration(ClerkSettings.SectionName)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.WebhookSecret),
                $"{nameof(ClerkSettings.WebhookSecret)} is required.");

        // Webhook handler turning Clerk user events into DB writes
        services.TryAddScoped<IClerkWebhookService, ClerkWebhook>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers R2 object storage: the uploader into the public bucket, and the private bucket as the store files go
    /// into, the reader of what it holds and the links to it. Everything is built lazily, so a host only needs the
    /// settings of what it reaches for.
    /// </summary>
    /// <param name="services">The service collection to add storage to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddStorage(this IServiceCollection services)
    {
        // R2 storage settings
        services.AddOptions<R2Settings>()
            .BindConfiguration(R2Settings.SectionName)
            .ValidateDataAnnotations();

        // The public bucket's uploader
        services.TryAddSingleton<IFileUploader, R2PublicUploader>();

        // The private bucket
        services.TryAddSingleton<R2PrivateStore>();

        // Exposed as the store files go into, the reader of what it holds and the links to its files, one instance
        // behind each
        services.TryAddSingleton<IPrivateObjectStore>(provider => provider.GetRequiredService<R2PrivateStore>());
        services.TryAddSingleton<IObjectReader>(provider => provider.GetRequiredService<R2PrivateStore>());
        services.TryAddSingleton<IPrivateFileLinks>(provider => provider.GetRequiredService<R2PrivateStore>());

        // How long the links to the private files work, and how many are kept
        services.AddOptions<PrivateFileLinkSettings>()
            .BindConfiguration(PrivateFileLinkSettings.SectionName)
            .ValidateDataAnnotations();

        // The clock the kept links age by
        services.TryAddSingleton<ISystemClock, SystemClock>();

        // Each read link kept a while, so browsers keep their copies. A host can register storage more than once and
        // Scrutor decorates again on every call, so the cache goes only over links nothing has decorated yet
        if (!services.Any(descriptor =>
                descriptor.ServiceType == typeof(IPrivateFileLinks) && descriptor.IsDecorated()))
            services.Decorate<IPrivateFileLinks, CachedPrivateFileLinks>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Wraps the registered <see cref="IFileUploader"/> in the deduping <see cref="TrackedFileUploader"/> and exposes
    /// that one instance as <see cref="ITrackedFileUploader"/>. The tracker keeps its ledgers in
    /// <paramref name="ledgerDirectory"/> so a re-run skips assets whose bytes are already on R2. Call after
    /// <see cref="AddStorage"/>, which registers the uploader being decorated.
    /// </summary>
    /// <param name="services">The service collection to add the tracking uploader to.</param>
    /// <param name="ledgerDirectory">
    /// The directory of the upload ledgers, kept across runs beside the tool's sources (gitignored).</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddTrackedFileUploader(
        this IServiceCollection services, string ledgerDirectory)
    {
        // Where the dedupe ledgers live
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(
            new UploadLedgerOptions { LedgerDirectory = ledgerDirectory }));

        // Decorate wraps the registered uploader in the tracker
        services.Decorate<IFileUploader, TrackedFileUploader>();

        // Expose that one decorated instance as the tracked uploader
        services.AddSingleton(provider => (ITrackedFileUploader)provider.GetRequiredService<IFileUploader>());

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the service that imports a bulk-import draft. Expects the DbContext from
    /// <see cref="AddMathCompsDbContext"/>, and an <see cref="ITrackedFileUploader"/> for the figures, whose upload
    /// ledger is the host's to place, injectable as a <see cref="Lazy{T}"/>.
    /// </summary>
    /// <param name="services">The service collection to add the bulk-import service to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddBulkImport(this IServiceCollection services)
    {
        // The import itself, dry runs included
        services.TryAddScoped<IDraftImportService, DraftImportService>();

        // The writer that raises the competition node and season a draft names.
        services.AddCompetitionTreeWriter();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the service that uploads the AI graders' results, with the reader whose numbering they are written
    /// in. Expects the DbContext from <see cref="AddMathCompsDbContext"/> and the host's own
    /// <see cref="IPreGradingRenderCheck"/>.
    /// </summary>
    /// <param name="services">The service collection to add the uploader to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPreGradingUpload(this IServiceCollection services)
    {
        // The reader of the solutions the results are about.
        services.AddAdminSolutions();

        // The upload itself, dry runs included.
        services.TryAddScoped<IPreGradingUploadService, PreGradingUploadService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the writer that raises a competition path's nodes and a season, together with the taxonomy source
    /// whose registry the writer is called with. Every tool that puts rows into the archive's tree needs them, so
    /// this stands on its own.
    /// </summary>
    /// <param name="services">The service collection to add the writer to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddCompetitionTreeWriter(this IServiceCollection services)
    {
        // The taxonomy source, which hands out the registry the writer is called with.
        services.AddLocalization();

        // The writer itself.
        services.TryAddScoped<ICompetitionTreeWriter, CompetitionTreeWriter>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the shared chat stack: the connection settings, one shared chat client, the retrying
    /// structured-completion caller, and the process's spend tally. The API key is required (from user secrets); the
    /// base URL comes from configuration. Each call names its own model.
    /// </summary>
    /// <param name="services">The service collection to add the chat stack to.</param>
    /// <param name="configuration">The application configuration carrying the <c>Llm</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddLlmChat(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection: base URL from appsettings, API key from user secrets.
        services.AddOptions<LlmSettings>()
            .Bind(configuration.GetSection(LlmSettings.SectionName))
            .ValidateDataAnnotations();

        // One connection for the whole run, pointed at the configured OpenAI-compatible endpoint.
        services.TryAddSingleton(serviceProvider =>
        {
            // Pull the connection settings.
            var settings = serviceProvider.GetRequiredService<IOptions<LlmSettings>>().Value;

            // The key every call is signed with, checked where the client is built, since the endpoint's address in the
            // settings is also read without one.
            if (string.IsNullOrWhiteSpace(settings.ApiKey))
                throw new InvalidOperationException(
                    $"{LlmSettings.SectionName}:{nameof(LlmSettings.ApiKey)} is not configured. Set it in user secrets.");

            // The client's options against the configured endpoint. The retry pipeline in LlmChatCaller is the only
            // place retrying is configured: the client's own retries would multiply against it.
            var clientOptions = new OpenAIClientOptions
            {
                Endpoint = new Uri(settings.BaseUrl),
                NetworkTimeout = settings.RequestTimeout,
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            };

            // Every request asks the endpoint to report the route that served it.
            clientOptions.AddPolicy(new RequestMetadataPolicy(), PipelinePosition.PerCall);

            // The OpenAI client over those options.
            return new OpenAIClient(new ApiKeyCredential(settings.ApiKey), clientOptions);
        });

        // The logging the caller writes each attempt to, which a host registering none still has to resolve.
        services.AddLogging();

        // The retrying structured-completion caller every chat consumer drives.
        services.TryAddSingleton<ILlmChatCaller, LlmChatCaller>();

        // Tallies the process's own spend so a run can report exactly what it cost.
        services.TryAddSingleton<ILlmSpendTracker, LlmSpendTracker>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the examiner: its per-step model configuration plus the engine that runs the generate → verify →
    /// revise loop. When <c>Examiner:UseFake</c> is set, the zero-cost <see cref="FakeExaminer"/> is registered
    /// instead of the real one, so the whole path can run without spending tokens. Assumes the chat stack is
    /// registered (see <see cref="AddLlmChat"/>).
    /// </summary>
    /// <param name="services">The service collection to add the examiner to.</param>
    /// <param name="configuration">The application configuration carrying the <c>Examiner</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddExaminer(this IServiceCollection services, IConfiguration configuration)
    {
        // The examiner loop config: the model knob for each step plus the revision cap. Validated at startup —
        // without ValidateOnStart, options validation is lazy and a broken section would only surface on the
        // first turn.
        services.AddOptions<ExaminerSettings>()
            .Bind(configuration.GetSection(ExaminerSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The examiner's config snapshot for a new session, read from disk and serialized once per process.
        services.TryAddSingleton<IExaminerConfigSnapshotProvider, ExaminerConfigSnapshotProvider>();

        // Whether this run uses the zero-cost fake engine.
        var useFake = configuration.GetValue<bool>($"{ExaminerSettings.SectionName}:UseFake");

        // Register whichever engine the flag selects, tolerating a double call (e.g. a host that wires the
        // examiner directly and the defense feature) rather than stacking a duplicate registration.
        if (useFake)
            services.TryAddScoped<IExaminer>(_ => new FakeExaminer());
        else
            services.TryAddScoped<IExaminer, Examiner>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the photo reader: its model call and page settings, and the reader that writes out a photographed
    /// page and cuts out its drawings. Assumes the chat stack is registered (see <see cref="AddLlmChat"/>).
    /// </summary>
    /// <param name="services">The service collection to add the photo reader to.</param>
    /// <param name="configuration">The application configuration carrying the <c>PhotoReader</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPhotoReader(this IServiceCollection services, IConfiguration configuration)
    {
        // The reading call and the page settings, validated at startup so a broken section fails before any photo.
        services.AddOptions<PhotoReaderSettings>()
            .Bind(configuration.GetSection(PhotoReaderSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The reader, which keeps no state of its own between photos.
        services.TryAddSingleton<IPhotoReader, PhotoReader>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the check of model ids against the lists of what is still served: its settings, the client reaching
    /// the lists, the reader of every list and the check over them. Assumes the chat stack is registered (see
    /// <see cref="AddLlmChat"/>), since its settings name the endpoint whose list is read.
    /// </summary>
    /// <param name="services">The service collection to add the check to.</param>
    /// <param name="configuration">The application configuration carrying the <c>ModelRetirement</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddModelRetirementCheck(
        this IServiceCollection services, IConfiguration configuration)
    {
        // The check's settings, validated at startup
        services.AddOptions<ModelRetirementSettings>()
            .Bind(configuration.GetSection(ModelRetirementSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The client reaching the lists, which names who is asking
        services.AddHttpClient(
            ModelCatalogues.HttpClientName,
            client => client.DefaultRequestHeaders.UserAgent.ParseAdd("MathComps"));

        // The reader of the lists
        services.TryAddSingleton<IModelCatalogues, ModelCatalogues>();

        // The check over them
        services.TryAddSingleton<IModelRetirementCheck, ModelRetirementCheck>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the defense feature: the examiner engine, the photo reader, the input/turn/spend caps and the ones a
    /// caller is told, the per-user turn gate, the lookup of what the examiner is told about a problem, the guard
    /// saying whether a student may argue a given target, the service that runs and persists defense conversations,
    /// the service that records the students' feedback on them, the service that reads and keeps the photos of their
    /// handwritten work, the links to those photos, and the service handing photos from a student's phone over to a
    /// composer open elsewhere. Assumes the chat stack is registered (see <see cref="AddLlmChat"/>) and, since the
    /// problem content is read back out of object storage and the photos are kept there, that <see cref="AddStorage"/>
    /// has run.
    /// </summary>
    /// <param name="services">The service collection to add the defense feature to.</param>
    /// <param name="configuration">The application configuration carrying the <c>Examiner</c>,
    /// <c>PhotoReader</c>, <c>DefenseLimits</c>, <c>DefenseContent</c> and <c>DefensePhotoHandoff</c> sections.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddDefenseServices(this IServiceCollection services, IConfiguration configuration)
    {
        // The engine that produces the examiner's replies.
        services.AddExaminer(configuration);

        // The reader the students' photos go through.
        services.AddPhotoReader(configuration);

        // The input, turn, and spend caps, validated at startup like the examiner's config.
        services.AddOptions<DefenseLimits>()
            .Bind(configuration.GetSection(DefenseLimits.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The caps a caller is told, read once from the defense caps and the photo reader's settings.
        services.TryAddSingleton<IDefenseLimitsProvider, DefenseLimitsProvider>();

        // How long the published handout content is trusted between revalidations.
        services.AddOptions<DefenseContentOptions>()
            .Bind(configuration.GetSection(DefenseContentOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The app's in-memory cache, pulled in here because the handout resolver below caches its reads in one.
        services.AddMemoryCache();

        // Resolves what the examiner is told, from whichever source the defense's target names.
        services.TryAddSingleton<IDefenseContentResolver<HandoutEnvironmentTarget>, HandoutDefenseContentResolver>();
        services.TryAddSingleton<IDefenseContentResolver<ProblemTarget>, ProblemDefenseContentResolver>();
        services.TryAddSingleton<IDefenseContentResolver<DefenseTarget>, DefenseContentResolver>();

        // Serializes a user's concurrent turns; shared process-wide, so a singleton.
        services.TryAddSingleton<IDefenseUserTurnGate, DefenseUserTurnGate>();

        // The service that runs and persists defense conversations.
        services.TryAddScoped<IDefenseSessionService, DefenseSessionService>();

        // The service that records what students thought of those conversations.
        services.TryAddScoped<IDefenseFeedbackService, DefenseFeedbackService>();

        // The service that reads and keeps the photos of the students' handwritten work.
        services.TryAddScoped<IDefensePhotoService, DefensePhotoService>();

        // The files of the students' photos: the links to them and to their drawings, and the drawings read back.
        services.TryAddSingleton<IDefensePhotoFiles, DefensePhotoFiles>();

        // How long a code sending photos from a student's phone works, validated at startup like the caps.
        services.AddOptions<DefensePhotoHandoffSettings>()
            .Bind(configuration.GetSection(DefensePhotoHandoffSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The service handing photos from a student's phone over to a composer open elsewhere.
        services.TryAddScoped<IDefensePhotoHandoffService, DefensePhotoHandoffService>();

        // What the defense target guard asks about a reader before it weighs a competition's gates against them,
        // and before it opens the proposals to them.
        services.AddOrganizationMembers();

        // Says whether a student may argue what a defense target names.
        services.TryAddScoped<IDefenseTargetGuard, DefenseTargetGuard>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the competitions the site hosts itself: the service backing what a student sees of them and what
    /// they do with an entry. Pulls in <see cref="AddLocalization"/> since a competition's name is read from the
    /// taxonomy. Registers the terms a hosted competition runs on and its note window, and expects the
    /// DbContext from <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the competition services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddCompetitionServices(this IServiceCollection services)
    {
        // A competition is named after the node it runs under, so bring the taxonomy registry along.
        services.AddLocalization();

        // The terms a hosted competition runs on, checked at startup so bad terms fail fast.
        services.AddOptions<HostedCompetitionOptions>()
            .BindConfiguration(HostedCompetitionOptions.ConfigurationSectionName)
            .Validate(
                options => options.MaxNoteChars > 0,
                $"{nameof(HostedCompetitionOptions.MaxNoteChars)} must be > 0.")
            .ValidateOnStart();

        // How long a student may still comment after an entry ends, checked at startup so a bad value fails fast.
        services.AddOptions<HostedNoteWindowOptions>()
            .BindConfiguration(HostedNoteWindowOptions.ConfigurationSectionName)
            .Validate(
                options => options.GraceMinutes >= 0,
                $"{nameof(HostedNoteWindowOptions.GraceMinutes)} must be >= 0.")
            .ValidateOnStart();

        // What the hosted competition service asks about a student before it holds them to a competition's
        // gates.
        services.AddOrganizationMembers();

        // Runs the competitions the site hosts itself.
        services.TryAddScoped<IHostedCompetitionService, HostedCompetitionService>();

        // Reads what every finished hosted group left behind.
        services.TryAddScoped<IHostedStatsService, HostedStatsService>();

        // The hosted competitions' note window.
        services.TryAddSingleton<IHostedNoteWindow, HostedNoteWindow>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the problem selection: reading all of it and its discussions, changing what the reviewers record about
    /// the proposals, filling and finalizing the boards, and settling who reaches a defense conversation. Expects the
    /// DbContext from <see cref="AddMathCompsDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the selection services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddProblemSelectionServices(this IServiceCollection services)
    {
        // A cycle is named after the node its rounds run under, so bring the taxonomy registry along.
        services.AddLocalization();

        // The check on a conversation reads whether the viewer is on its organization's list.
        services.AddOrganizationMembers();

        // The discussions are comment threads, read and marked seen through the comment services.
        services.AddUserServices();

        // The read.
        services.TryAddScoped<IProblemSelectionService, ProblemSelectionService>();

        // The selection's discussions, and how far each reviewer has seen them.
        services.TryAddScoped<ISelectionDiscussionService, SelectionDiscussionService>();

        // Who reaches a defense conversation.
        services.TryAddScoped<IConversationAccess, ConversationAccess>();

        // The changes to the proposals.
        services.TryAddScoped<IProposalService, ProposalService>();

        // The changes to the boards.
        services.TryAddScoped<ISelectionBoardService, SelectionBoardService>();

        // Finalizing the boards.
        services.TryAddScoped<IBoardFinalizationService, BoardFinalizationService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Adds the services reviewing one defense conversation: reading it back with links to the photos its messages
    /// went out with, recording how far it has been read, and keeping the notes written about it. Assumes, since the
    /// photos are kept in object storage, that <see cref="AddStorage"/> has run.
    /// </summary>
    /// <param name="services">The service collection to add the review services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddConversationReviewServices(this IServiceCollection services)
    {
        // The service that reads a conversation back and records how far it has been read.
        services.TryAddScoped<IConversationReviewService, ConversationReviewService>();

        // The links to the photos the conversation's messages went out with.
        services.TryAddSingleton<IDefensePhotoFiles, DefensePhotoFiles>();

        // The service that keeps what gets written down about a conversation.
        services.TryAddScoped<IReviewNoteService, ReviewNoteService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Adds the admin services: the queue of every student's defense conversations, the feed of the notes written
    /// across them, and grading the hosted groups with the mail it sends a student once their round is graded.
    /// Expects the hosted competitions' note window from <see cref="AddCompetitionServices"/> and the site from
    /// <see cref="AddSiteSettings"/>.
    /// </summary>
    /// <param name="services">The service collection to add the admin services to.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminServices(this IServiceCollection services)
    {
        // Both the queue and the notes feed are read a page at a time, by the server's bounds.
        services.AddPaginationOptions();

        // The reader of when a student started preparing the competitions, which decides whether anybody grades
        // their runs.
        services.AddOrganizationMembers();

        // The service that reads every student's conversations as a queue.
        services.TryAddScoped<IAdminDefenseReviewService, AdminDefenseReviewService>();

        // The service that reads the notes written across them as one feed.
        services.TryAddScoped<IAdminNoteService, AdminNoteService>();

        // The writer of the mail telling a student their graders are done with a round.
        services.TryAddScoped<IResultsMailWriter, ResultsMailWriter>();

        // The service that grades the hosted groups.
        services.TryAddScoped<IAdminGradingService, AdminGradingService>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers where the site lives, how it is reached, and the zone it gives its dates in, checked at startup.
    /// </summary>
    /// <param name="services">The service collection to add the site settings to.</param>
    /// <param name="configuration">The application configuration carrying the <c>Site</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddSiteSettings(this IServiceCollection services, IConfiguration configuration)
    {
        // The site's addresses and the zone it gives its dates in, checked at startup
        services.AddOptions<SiteSettings>()
            .Bind(configuration.GetSection(SiteSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the site's mail: the sender, and the outbox a background loop sends from. Mail goes out through
    /// Resend only where a Resend key is configured, and only to the log anywhere else. Outside production a key also
    /// needs <see cref="MailSettings.RedirectTo"/>, and startup fails without it. Expects the DbContext from
    /// <see cref="AddMathCompsDbContext"/> and the site from <see cref="AddSiteSettings"/>.
    /// </summary>
    /// <param name="services">The service collection to add the mail to.</param>
    /// <param name="configuration">
    /// The application configuration carrying the <c>Mail</c> and <c>MailOutbox</c> sections.
    /// </param>
    /// <param name="environment">The environment the host runs in.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddMail(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // The key and the redirect, checked at startup
        services.AddOptions<MailSettings>()
            .Bind(configuration.GetSection(MailSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The settings as bound, read here because the key decides which sender there is at all
        var settings = configuration.GetSection(MailSettings.SectionName).Get<MailSettings>();

        // A key outside production with nowhere to redirect would mail the real people in a copy of the data
        if (!environment.IsProduction()
            && !string.IsNullOrWhiteSpace(settings?.ResendApiKey)
            && string.IsNullOrWhiteSpace(settings.RedirectTo))
            throw new InvalidOperationException(
                $"{MailSettings.SectionName}:{nameof(MailSettings.ResendApiKey)} is set in the "
                + $"{environment.EnvironmentName} environment without "
                + $"{MailSettings.SectionName}:{nameof(MailSettings.RedirectTo)}. Set it, say to delivered@resend.dev.");

        // Without a key, the log is the only place mail goes
        if (string.IsNullOrWhiteSpace(settings?.ResendApiKey))
            services.TryAddSingleton<IMailSender, LoggingMailSender>();

        // With a key, mail goes out through Resend
        else
        {
            // The client Resend is reached through, carrying its address and the key
            services.AddHttpClient(ResendMailSender.HttpClientName, client =>
            {
                // Resend's API
                client.BaseAddress = new Uri("https://api.resend.com/");

                // Every request signed with the key
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", settings.ResendApiKey);

                // Who is calling, which Resend refuses a request without
                client.DefaultRequestHeaders.UserAgent.ParseAdd("MathComps");
            });

            // The sender posting through the Resend client
            services.TryAddSingleton<IMailSender, ResendMailSender>();
        }

        // How the outbox sends, checked at startup
        services.AddOptions<MailOutboxSettings>()
            .Bind(configuration.GetSection(MailOutboxSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The outbox every mail waits in until it goes
        services.TryAddSingleton<IMailOutbox, MailOutbox>();

        // Builder pattern
        return services;
    }

    /// <summary>
    /// Registers the mail about new messages in grade conversations, which a background loop writes and queues in
    /// the outbox from <see cref="AddMail"/>. Expects the DbContext from <see cref="AddMathCompsDbContext"/> and the
    /// site from <see cref="AddSiteSettings"/>.
    /// </summary>
    /// <param name="services">The service collection to add the mail to.</param>
    /// <param name="configuration">The application configuration carrying the <c>GradeMessageMail</c> section.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddGradeMessageMail(this IServiceCollection services, IConfiguration configuration)
    {
        // When each mail is written, checked at startup
        services.AddOptions<GradeMessageMailSettings>()
            .Bind(configuration.GetSection(GradeMessageMailSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The competitions' names and addresses the mail is written with
        services.AddLocalization();

        // The mailer writing the notices into mails
        services.TryAddSingleton<IGradeMessageMailer, GradeMessageMailer>();

        // Builder pattern
        return services;
    }
}

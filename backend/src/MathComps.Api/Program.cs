using MathComps.Api.Constants;
using MathComps.Api.Errors;
using MathComps.Api.Extensions;
using MathComps.Api.Workers;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Options;
using MathComps.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.IdentityModel.Tokens;
using MathComps.Domain.Localization;
using Sentry.Extensibility;

// Standard ASP.NET Core app
var builder = WebApplication.CreateBuilder(args);

// Cross-service config shared with the examiner CLI, copied to output from Infrastructure: the LLM endpoint,
// the examiner engine's per-step models, and the photo reader's call and page settings. Kept here so the API
// and CLI don't repeat them.
// These files ship only in the build output (transitively from Infrastructure), not the project dir, so
// resolve them from the output directory rather than the content root — otherwise `dotnet run`, whose
// content root is the project dir, can't find them. Each file takes an optional per-environment overlay,
// and env vars are re-asserted last so they, and the overlays, can override these sections (which would
// otherwise sit on top of the whole default chain).
builder.Configuration
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFileWithEnvironmentOverlay("appsettings.llm.json", builder.Environment)
    .AddJsonFileWithEnvironmentOverlay("appsettings.examiner.json", builder.Environment)
    .AddJsonFileWithEnvironmentOverlay("appsettings.photo-reader.json", builder.Environment)
    .AddEnvironmentVariables();

// Basic security stuff
builder.Services.AddRateLimiting(builder.Configuration);
builder.Services.AddCorsConfiguration(builder.Configuration);

// JWT authentication for Clerk
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Parse the Clerk configuration
        var authority = builder.Configuration.GetSection("Authentication:Clerk")["Authority"]
            ?? throw new InvalidOperationException("Clerk authority not found");

        // Tell the middleware where to find the keys (OIDC Discovery)
        options.Authority = authority;

        // Prevent mapping of standard claims (like 'sub') to .NET specific types
        options.MapInboundClaims = false;

        // Setup the validation rules
        options.TokenValidationParameters = new TokenValidationParameters
        {
            // Make sure the token is from Clerk
            ValidateIssuer = true,
            ValidIssuer = authority,

            // Don't allow expired tokens
            ValidateLifetime = true,

            // Clerk tokens don't have an audience by default
            ValidateAudience = false,

            // The flat Role claim Clerk shapes from public_metadata drives RequireRole
            RoleClaimType = ClerkClaims.RoleClaimType
        };

        // Give the middleware's own rejections the same coded problem body an endpoint failure carries
        options.Events = new JwtBearerEvents
        {
            // A missing, malformed, or expired token challenges before any endpoint runs
            OnChallenge = async challengeContext =>
            {
                // Take over the response so the default bare 401 doesn't get written
                challengeContext.HandleResponse();

                // Resolve the problem writer for this request
                var problemDetailsService = challengeContext.HttpContext.RequestServices
                    .GetRequiredService<IProblemDetailsService>();

                // Write our coded 401
                await ProblemResponseWriter.WriteAsync(
                    problemDetailsService,
                    challengeContext.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    nameof(ApiErrorCode.Unauthenticated),
                    "Authentication is required for this endpoint.");
            },

            // An authenticated caller who fails the role/policy check is forbidden
            OnForbidden = async forbiddenContext =>
            {
                // Resolve the problem writer for this request
                var problemDetailsService = forbiddenContext.HttpContext.RequestServices
                    .GetRequiredService<IProblemDetailsService>();

                // Write our coded 403
                await ProblemResponseWriter.WriteAsync(
                    problemDetailsService,
                    forbiddenContext.HttpContext,
                    StatusCodes.Status403Forbidden,
                    nameof(ApiErrorCode.Forbidden),
                    "You do not have permission to perform this action.");
            }
        };
    });

// Authorization to secure endpoints, with the policies they require
builder.Services.AddApiAuthorization();

// Basic observability
builder.Services.AddLogging();

// The line a request logs when it ends: what was asked, how it was answered and how long it took
builder.Services.AddHttpLogging(options =>
{
    // The method, path, status and duration
    options.LoggingFields = HttpLoggingFields.RequestMethod
        | HttpLoggingFields.RequestPath
        | HttpLoggingFields.ResponseStatusCode
        | HttpLoggingFields.Duration;

    // The request and its response as one entry
    options.CombineLogs = true;
});

// The caller's Clerk id on the request line
builder.Services.AddHttpLoggingInterceptor<ClerkIdHttpLoggingInterceptor>();

// Errors reach Better Stack over the Sentry protocol, out of the lines logged at Error. GlobalExceptionHandler
// writes one for an unexpected fault and for a refusal only a bug can cause. It answers the routine refusals too,
// and the SDK's middleware finds every one of them again on IExceptionHandlerFeature once the pipeline unwinds,
// so a bad slug's 404 would file as an error.
builder.WebHost.UseSentry(options =>
{
    // Send a JSON request body with every event when it is under 10,000 bytes. A defense turn's own words and a Clerk
    // webhook's account data go with it, deliberately. A turn written up to its length cap can pass that size.
    options.MaxRequestBodySize = RequestSize.Medium;

    // Every error is tagged with its caller: the API's own work, unless a request's processor names the sender
    options.DefaultTags[RequestContextSentryEventProcessor.CallerTag] = CallerKind.Background;

    // Each model going away files an error of its own, though every one is logged from the same line. Added on the
    // options, since a processor registered as a service runs only for errors inside a request.
    options.AddExceptionProcessor(new ModelRetirementExceptionProcessor());

    // The last pass over an event before it leaves
    options.SetBeforeSend((sentryEvent, _) =>
    {
        // Drop the middleware's second capture, which would file every refusal the handler answered, routine ones
        // included. nameof lands on the right string because Sentry's label for that feature happens to be the
        // type's name.
        if (sentryEvent.SentryExceptions?.Any(
                entry => entry.Mechanism?.Type == nameof(IExceptionHandlerFeature)) is true)
            return null;

        // The SDK forwards every request header it wasn't told to redact, and Traefik writes the caller's
        // address into both of these, so a student's IP would ride out to a third party on every error.
        sentryEvent.Request.Headers.Remove("X-Real-Ip");
        sentryEvent.Request.Headers.Remove("X-Forwarded-For");

        // What survives is a line logged at Error
        return sentryEvent;
    });
});

// Each error's caller, route and language, and the Clerk id of the account its request acts for
builder.Services.AddSingleton<ISentryEventProcessor, RequestContextSentryEventProcessor>();

// Drop the body readers UseSentry registered above, one of which reads any body as text, a small uploaded file included
builder.Services.RemoveAll<IRequestPayloadExtractor>();

// Read a JSON body alone into an error
builder.Services.AddSingleton<IRequestPayloadExtractor, JsonRequestPayloadExtractor>();

// The database check makes /health mean the API can serve a request.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<MathCompsDbContext>();

// RFC 9457 problem responses plus the last-resort handler for exceptions that escape the endpoints
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Configure JSON serialization for controllers/minimal APIs
builder.Services.Configure<JsonOptions>(options =>
{
    // Enums travel as camelCase strings, the single shape every client reads them in
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));

    // A body missing a constructor parameter that has no default is refused as a 400
    options.SerializerOptions.RespectRequiredConstructorParameters = true;

    // A polymorphic object's kind is read wherever it sits among the object's keys
    options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;

    // A polymorphic object naming no kind is refused as a 400. Its abstract base has nothing to build, and the
    // NotSupportedException the serializer throws for that escapes binding as a 500
    options.SerializerOptions.TypeInfoResolver = new DefaultJsonTypeInfoResolver
    {
        Modifiers =
        {
            typeInfo =>
            {
                // Only an abstract polymorphic object, the one with no type of its own to fall back on
                if (typeInfo is
                    { Kind: JsonTypeInfoKind.Object, PolymorphismOptions: { } polymorphism, Type.IsAbstract: true })
                    typeInfo.CreateObject = () => throw new JsonException(
                        $"A {typeInfo.Type.Name} must carry '{polymorphism.TypeDiscriminatorPropertyName}'.");
            },
        },
    };
});

// Make sure we have DB
builder.Services.AddMathCompsDbContext(builder.Configuration);

// Problem browsing and filtering
builder.Services.AddProblemServices();

// User accounts and comments
builder.Services.AddUserServices();

// Object storage, which the defense feature reads its problem content back out of and keeps the students' photos in
builder.Services.AddStorage();

// The shared chat stack and the AI-examiner defense feature
builder.Services.AddLlmChat(builder.Configuration);
builder.Services.AddDefenseServices(builder.Configuration);

// The check that the models the chat steps name are still served
builder.Services.AddModelRetirementCheck(builder.Configuration);

// The loop running it
builder.Services.AddHostedService<ModelRetirementWorker>();

// The competitions the site hosts itself
builder.Services.AddCompetitionServices();

// Reviewing one defense conversation, as an admin or as the problem selection's reviewer
builder.Services.AddConversationReviewServices();

// The admin's queue of defense conversations, its notes feed and grading
builder.Services.AddAdminServices();

// The selection the hosted competitions' papers are picked in
builder.Services.AddProblemSelectionServices();

// The Clerk webhook handler
builder.Services.AddClerkWebhook();

// Where the site lives and how it is reached
builder.Services.AddSiteSettings(builder.Configuration);

// The site's mail, and the loop sending whatever is due
builder.Services.AddMail(builder.Configuration, builder.Environment);
builder.Services.AddHostedService<MailOutboxWorker>();

// The mail about new messages in grade conversations, and the loop writing it
builder.Services.AddGradeMessageMail(builder.Configuration);
builder.Services.AddHostedService<GradeMessageMailWorker>();

// Request localization for Accept-Language header support
// Auto-detect supported cultures from the Language enum
var supportedCultures = Enum.GetValues<Language>()
    .Select(lang => new CultureInfo(lang.ToString().ToLowerInvariant()))
    .ToArray();

// Get default locale from configuration
var defaultLocale = builder.Configuration
    .GetSection(LocalizationOptions.ConfigurationSectionName)
    .Get<LocalizationOptions>()
    ?.DefaultLocale
    ?? throw new InvalidOperationException("Localization options not configured.");

// Configure request localization
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    // Set default locale based on the configuration
    options.DefaultRequestCulture = new RequestCulture(defaultLocale.ToString().ToLowerInvariant());

    // Set supported cultures
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;

    // Use Accept-Language header as the primary source
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
});

// The app configured
var app = builder.Build();

// We can take requests from the website. A preflight is answered right here, so it never reaches the request
// logging below.
app.UseCors();

// Log requests ahead of the middleware below, so a refusal from any of them gets its entry too. A fault's
// entry is written as it unwinds out of the logging, so inside the exception handler it would carry the 200
// standing before the handler wrote its 500.
app.UseHttpLogging();

// Catch anything that escapes the endpoints and render it as a clean problem response
app.UseExceptionHandler();

// Enable request localization (must be early in the pipeline)
app.UseRequestLocalization();

// Configure the HTTP request pipeline
app.ConfigureSecurityPipeline(app.Environment);
app.ConfigureStandardPipeline();

// Actual endpoints mappings happen here
app.MapApiEndpoints();
app.MapWebhookEndpoints();

// Run the API
await app.RunAsync();

using MathComps.Cli.Grading.Commands;
using MathComps.Cli.Grading.RenderCheck;
using MathComps.Infrastructure.Extensions;
using MathComps.Infrastructure.Services.PreGradings;
using MathComps.Shared.Cli.Commands;
using MathComps.Shared.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

// Bootstrap the tool and run one of its commands, status when none is named.
return await CliApp.Create<Program>()
    .RequireConfigFile("appsettings.json")
    .ConfigureServices((services, configuration) =>
    {
        // The database holding the rounds, entries and conversations.
        services.AddMathCompsDbContext(configuration);

        // The reader of a group's solutions.
        services.AddAdminSolutions();

        // The private store the photographed pages are kept in, built only once a page is read.
        services.AddStorage();
        services.AddTransient(typeof(Lazy<>), typeof(LazyService<>));

        // What puts the AI graders' results in the database.
        services.AddPreGradingUpload();

        // The site's renderer, which every text of the results has to get through.
        services.AddSingleton<IPreGradingRenderCheck, WebPreGradingRenderCheck>();
    })
    .RunAsync<StatusCommand>(args, configurator =>
    {
        // Where each solution stands.
        configurator.AddCommand<StatusCommand>("status");

        // The finished solutions, written out as files.
        configurator.AddCommand<ExportCommand>("export");

        // What the agents of a run read, and the workflow's input.
        configurator.AddCommand<PrepareCommand>("prepare");

        // A finished run turned into its files.
        configurator.AddCommand<CollectCommand>("collect");

        // The results of a run, checked without the database.
        configurator.AddCommand<CheckCommand>("check");

        // What a run's agents ran on and opened.
        configurator.AddCommand<AuditCommand>("audit");

        // The AI graders' results, put in the database.
        configurator.AddCommand<UploadCommand>("upload");
    });

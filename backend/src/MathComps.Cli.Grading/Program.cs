using MathComps.Cli.Grading.Commands;
using MathComps.Infrastructure.Extensions;
using MathComps.Shared.Cli.Commands;

// Bootstrap the tool and run one of its commands, status when none is named.
return await CliApp.Create<Program>()
    .RequireConfigFile("appsettings.json")
    .ConfigureServices((services, configuration) =>
    {
        // The database holding the rounds, entries and conversations.
        services.AddMathCompsDbContext(configuration);

        // The reader of a group's solutions.
        services.AddAdminSolutions();

        // What puts the AI graders' results in the database.
        services.AddPreGradingUpload();
    })
    .RunAsync<StatusCommand>(args, configurator =>
    {
        // Where each solution stands.
        configurator.AddCommand<StatusCommand>("status");

        // The finished solutions, written out as files.
        configurator.AddCommand<ExportCommand>("export");

        // The AI graders' results, put in the database.
        configurator.AddCommand<UploadCommand>("upload");
    });

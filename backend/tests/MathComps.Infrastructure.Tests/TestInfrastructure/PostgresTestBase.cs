using MathComps.Infrastructure.Persistence;
using MathComps.Infrastructure.Services.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// Base class for integration tests using a shared PostgreSQL container.
/// Each test gets its own isolated database within the shared container, copied from the
/// migrated template, seeded afresh and dropped once the test ends, ensuring test isolation
/// while avoiding the overhead of container startup per test.
/// </summary>
/// <typeparam name="TService">The service type to resolve for test execution.</typeparam>
/// <param name="fixture">The shared PostgreSQL container fixture.</param>
[Collection(PostgresTestCollection.Name)]
public abstract class PostgresTestBase<TService>(PostgresContainerFixture fixture) : IAsyncLifetime where TService : class
{
    /// <summary>
    /// Unique database name for this test.
    /// </summary>
    private readonly string _dbName = $"mathcomps_test_{Guid.NewGuid():N}";

    /// <summary>
    /// The connection string for this test's database.
    /// </summary>
    private string? _connectionString;

    /// <inheritdoc/>
    public virtual async Task InitializeAsync()
    {
        // Get connection string for our unique database
        _connectionString = fixture.GetConnectionString(_dbName);

        // Copy the fixture's migrated template into this test's own database. Nothing can connect to that
        // database until this runs.
        await fixture.CreateDatabaseFromTemplateAsync(_dbName);

        // Create the DB context using the service provider
        await using var serviceProvider = CreateServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MathCompsDbContext>();

        // Seed the database with test data
        await SeedDataAsync(context);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Drops this test's database. The container's data directory is deleted in one time-limited Docker request
    /// when the run ends, so the directory must not grow with every test.
    /// </remarks>
    public Task DisposeAsync() => fixture.DropDatabaseAsync(_dbName);

    /// <summary>
    /// Creates a service provider configured with the test database connection string.
    /// </summary>
    /// <param name="overrides">
    /// What one test needs registered differently from the rest of its class, applied after
    /// <see cref="ConfigureServices"/> so it wins.
    /// </param>
    /// <returns>A configured service provider ready for dependency injection.</returns>
    protected ServiceProvider CreateServiceProvider(Action<IServiceCollection>? overrides = null)
        => TestServiceProvider.Build(_connectionString!, services =>
        {
            // Let a derived class add or replace registrations (e.g. a fake for an external dependency).
            ConfigureServices(services);

            // And let one test differ from its class, e.g. in the options the service under test reads.
            overrides?.Invoke(services);
        });

    /// <summary>
    /// Hook for derived classes to add or override service registrations before the provider is built — e.g. to
    /// supply a fake for an external dependency the service under test needs. The base does nothing.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
        // No extra registrations by default.
    }

    /// <summary>
    /// Seeds the test database with data specific to the derived test class.
    /// </summary>
    /// <param name="context">The database context to seed with test data.</param>
    /// <returns>A task representing the asynchronous seeding operation.</returns>
    protected abstract Task SeedDataAsync(MathCompsDbContext context);

    /// <summary>
    /// Executes a test action within a managed service scope.
    /// Creates a service provider, creates a scope, resolves the specified service,
    /// executes the test action, and ensures key resources are disposed.
    /// </summary>
    /// <param name="testAction">The test action to execute with the resolved service.</param>
    /// <param name="overrides"><inheritdoc cref="CreateServiceProvider" path="/param[@name='overrides']"/></param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    protected async Task RunTestAsync(
        Func<TService, Task> testAction, Action<IServiceCollection>? overrides = null)
    {
        // Get the service provider
        await using var serviceProvider = CreateServiceProvider(overrides);

        // Services are scoped to ensure they are disposed after the test
        await using var scope = serviceProvider.CreateAsyncScope();

        // Get the service
        var service = scope.ServiceProvider.GetRequiredService<TService>();

        // Execute the test action
        await testAction(service);
    }

    /// <summary>
    /// Runs a body against a fresh scope over the same database, so assertions can read the rows the service under
    /// test committed, and so a test can put the database into the state it wants before calling that service.
    /// </summary>
    /// <param name="query">The body, handed a fresh context. It may write, so long as it saves.</param>
    /// <returns>A task representing the body.</returns>
    protected async Task QueryAsync(Func<MathCompsDbContext, Task> query)
    {
        // A new provider over the same connection string sees the committed rows.
        await using var provider = CreateServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MathCompsDbContext>();
        await query(context);
    }

    /// <summary>
    /// Runs a body against a fresh scope over the same database, handing it a context plus a resolved service, so
    /// a test can read or write through either.
    /// </summary>
    /// <typeparam name="TResolved">The companion service to resolve alongside the context.</typeparam>
    /// <param name="query">The body, handed a fresh context and the resolved service. It may write.</param>
    /// <returns>A task representing the body.</returns>
    protected async Task QueryAsync<TResolved>(Func<MathCompsDbContext, TResolved, Task> query) where TResolved : notnull
    {
        // A new provider over the same connection string sees the committed rows.
        await using var provider = CreateServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MathCompsDbContext>();
        var resolved = scope.ServiceProvider.GetRequiredService<TResolved>();
        await query(context, resolved);
    }

    /// <summary>
    /// Runs a body against a fresh scope over the same database, handing it a context plus a resolved service, and
    /// hands back what the body produced, so a test can read through a service other than the one under test.
    /// </summary>
    /// <typeparam name="TResolved">The companion service to resolve alongside the context.</typeparam>
    /// <typeparam name="TValue">The value type the body returns.</typeparam>
    /// <param name="query">The body, handed a fresh context and the resolved service. It may write.</param>
    /// <returns>The value the body produced.</returns>
    protected async Task<TValue> QueryValueAsync<TResolved, TValue>(
        Func<MathCompsDbContext, TResolved, Task<TValue>> query) where TResolved : notnull
    {
        // A new provider over the same connection string sees the committed rows.
        await using var provider = CreateServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MathCompsDbContext>();
        var resolved = scope.ServiceProvider.GetRequiredService<TResolved>();
        return await query(context, resolved);
    }

    /// <summary>
    /// Reads the competition taxonomy as the test's database holds it now, through a fresh read scope. The deriving
    /// class registers <see cref="IMetadataLocalizationService"/>, directly or through a service that needs it.
    /// </summary>
    /// <returns>The taxonomy.</returns>
    protected Task<TaxonomyRegistry> ReadRegistryAsync() =>
        // The taxonomy read afresh, so it holds every row committed so far
        QueryValueAsync<IMetadataLocalizationService, TaxonomyRegistry>((_, localization) =>
            localization.ReadRegistryAsync());

    /// <summary>
    /// Reads a single value from a fresh read scope against the same database — for assertions that need one figure
    /// (e.g. a row count or timestamp) read back after the service under test has committed.
    /// </summary>
    /// <typeparam name="TValue">The value type the query returns.</typeparam>
    /// <param name="query">The query body, handed a fresh context.</param>
    /// <returns>The value the query produced.</returns>
    protected async Task<TValue> QueryValueAsync<TValue>(Func<MathCompsDbContext, Task<TValue>> query)
    {
        // A new provider over the same connection string sees the committed rows.
        await using var provider = CreateServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MathCompsDbContext>();
        return await query(context);
    }

    /// <summary>
    /// Waits until some connection to this test's database is queued behind a lock, so a test holding a lock by hand
    /// knows the call it started is now waiting on it.
    /// </summary>
    /// <returns>A task that completes once a connection waits on a lock.</returns>
    protected async Task WaitForLockWaiterAsync()
    {
        // Asked often, for a few seconds at most
        for (var attempt = 0; attempt < 200; attempt += 1)
        {
            // How many connections to this database are waiting on a lock right now
            var waiters = await QueryValueAsync(context => context.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT count(*)::int AS "Value" FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock'
                    """)
                .SingleAsync());

            // One is what the test was waiting for
            if (waiters > 0)
                return;

            // Otherwise give it a moment
            await Task.Delay(25);
        }

        // Nothing ever queued, which is what a call taking no lock looks like
        throw new TimeoutException("Nothing ever waited on a lock.");
    }
}

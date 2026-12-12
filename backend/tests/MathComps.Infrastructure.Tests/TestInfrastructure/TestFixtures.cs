namespace MathComps.Infrastructure.Tests.TestInfrastructure;

/// <summary>
/// The committed fixture files tests read, which the project copies under <c>Fixtures</c> in the test output.
/// </summary>
public static class TestFixtures
{
    /// <summary>
    /// Resolves a fixture file in the test output.
    /// </summary>
    /// <param name="folder">The fixture's folder under <c>Fixtures</c>.</param>
    /// <param name="relativePath">The fixture's path within that folder.</param>
    /// <returns>The fixture's absolute path.</returns>
    public static string PathOf(string folder, string relativePath) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", folder, relativePath);
}

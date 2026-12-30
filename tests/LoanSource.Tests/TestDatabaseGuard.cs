using System.Runtime.CompilerServices;

namespace LoanSource.Tests;

/// <summary>
/// The tests start the application in Development, where it updates the developer's own database. This turns
/// that off before any test runs. An environment variable also wins over User Secrets.
/// </summary>
internal static class TestDatabaseGuard
{
    [ModuleInitializer]
    internal static void KeepTestsAwayFromTheDatabase() =>
        Environment.SetEnvironmentVariable("Database__UpdateOnStartup", "false");
}

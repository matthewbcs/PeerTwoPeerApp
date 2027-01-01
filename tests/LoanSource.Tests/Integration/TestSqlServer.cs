using LoanSource.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>
/// Finds the SQL Server for the integration tests. The server and sign-in are reused, but never the database.
/// See Docs/IntegrationTests.md.
/// </summary>
internal static class TestSqlServer
{
    /// <summary>An environment variable with a connection string. The tests then fail instead of being skipped.</summary>
    public const string Variable = "LOANSOURCE_TEST_SQLSERVER";

    private static readonly Lazy<string?> Unavailable = new(Connect);

    /// <summary>Why the tests cannot run, or null when they can. Connects once per test run.</summary>
    public static string? SkipReason => Unavailable.Value;

    /// <summary>A connection string for a database on the test server.</summary>
    public static string ConnectionStringFor(string database)
    {
        // A short timeout, because a local server answers quickly or not at all.
        var connection = new SqlConnectionStringBuilder(FindServer())
        {
            InitialCatalog = database,
            ConnectTimeout = 5
        };

        // This would open a developer's own database file, whatever the database name says.
        connection.AttachDBFilename = "";
        return connection.ConnectionString;
    }

    private static string? Connect()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            return null;
        }

        try
        {
            using var connection = new SqlConnection(ConnectionStringFor("master"));
            connection.Open();
            return null;
        }
        catch (Exception exception)
        {
            return $"Needs a SQL Server. See Docs/IntegrationTests.md. {exception.Message}";
        }
    }

    private static string FindServer()
    {
        var chosen = Environment.GetEnvironmentVariable(Variable);
        if (!string.IsNullOrWhiteSpace(chosen))
        {
            return chosen;
        }

        // The same server as the application on this machine. This reads only the development settings, so a
        // server's own connection string in an environment variable is never used.
        using var factory = new WebApplicationFactory<Program>();
        var folder = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var settings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(folder, "appsettings.Development.json"))
            .AddUserSecrets<Program>(optional: true)
            .Build();

        return settings.GetConnectionString(DependencyInjection.ConnectionStringName)
            ?? throw new InvalidOperationException("The development settings have no connection string.");
    }
}

/// <summary>A test that needs a real SQL Server. It is skipped, with the reason, when there is none.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute() => Skip = TestSqlServer.SkipReason;
}

/// <summary>The same as <see cref="SqlServerFactAttribute"/>, for a test that runs once for each set of values.</summary>
public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute() => Skip = TestSqlServer.SkipReason;
}

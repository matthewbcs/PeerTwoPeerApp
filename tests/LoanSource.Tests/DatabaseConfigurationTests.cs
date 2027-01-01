using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>Checks the database settings through the real application. None of these tests need a SQL Server.</summary>
public class DatabaseConfigurationTests
{
    private const string Setting = "ConnectionStrings:DefaultConnection";

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Context_UsesSqlServerWithTheConfiguredConnection(string environment)
    {
        using var factory = CreateApp(environment, "Server=db.invalid;Database=Configured;Integrated Security=True");
        using var scope = factory.Services.CreateScope();

        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;

        Assert.True(database.IsSqlServer());
        var connection = database.GetDbConnection();
        Assert.Equal("db.invalid", connection.DataSource);
        Assert.Equal("Configured", connection.Database);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MissingConnection_FailsOnlyWhenTheContextIsNeeded(string connectionString)
    {
        using var factory = CreateApp("Production", connectionString);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");
        response.EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var exception = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());

        Assert.Contains($"{Setting} is missing", exception.Message);
    }

    [Fact]
    public void CommittedSettings_HaveNoCredentialsAndNoProductionConnection()
    {
        using var factory = CreateApp("Development");
        var folder = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        // Reads the files directly, so a developer's own User Secrets do not affect the result.
        var shared = new ConfigurationBuilder().AddJsonFile(Path.Combine(folder, "appsettings.json")).Build();
        var development = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(folder, "appsettings.Development.json")).Build();

        Assert.Null(shared[Setting]);
        var connection = new SqlConnectionStringBuilder(development[Setting]);
        Assert.True(connection.IntegratedSecurity);
        Assert.Empty(connection.UserID);
        Assert.Empty(connection.Password);
    }

    private static WebApplicationFactory<Program> CreateApp(string environment, string? connectionString = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            if (connectionString is not null)
            {
                builder.UseSetting(Setting, connectionString);
            }
        });
}

using System.Data.Common;
using LoanSource.Application.Accounts;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>Checks when the application updates the database at startup. Every connection is blocked.</summary>
public class DatabaseStartupTests
{
    private const string Setting = "Database:UpdateOnStartup";

    [Theory]
    [InlineData("Development", "true", true)]
    [InlineData("Development", "false", false)]
    [InlineData("Production", "true", false)]
    [InlineData("Staging", "true", false)]
    public async Task Startup_UpdatesTheDatabaseOnlyInDevelopment(string environment, string setting, bool expected)
    {
        var connections = new BlockedConnections();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting(Setting, setting);
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=Blocked");
            builder.ConfigureTestServices(services => services.ConfigureDbContext<ApplicationDbContext>(
                options => options.AddInterceptors(connections)));
        });

        using var client = factory.CreateClientSignedInAs(RoleNames.Borrower);
        using var response = await client.GetAsync("/");

        // The dashboard opens even when the update fails.
        response.EnsureSuccessStatusCode();
        Assert.Equal(expected, connections.Attempts > 0);
    }

    [Fact]
    public void CommittedSettings_TurnItOnForDevelopmentOnly()
    {
        using var factory = new WebApplicationFactory<Program>();
        var folder = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;

        string? Read(string file) =>
            new ConfigurationBuilder().AddJsonFile(Path.Combine(folder, file)).Build()[Setting];

        Assert.Null(Read("appsettings.json"));
        Assert.Equal("True", Read("appsettings.Development.json"));
    }

    private sealed class BlockedConnections : DbConnectionInterceptor
    {
        public int Attempts { get; private set; }

        public override InterceptionResult ConnectionOpening(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result) => throw Block();

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default) => throw Block();

        private InvalidOperationException Block()
        {
            Attempts++;
            return new InvalidOperationException("Tests must not connect to a database.");
        }
    }
}

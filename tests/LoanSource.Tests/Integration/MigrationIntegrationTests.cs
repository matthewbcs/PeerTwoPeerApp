using LoanSource.Application.Accounts;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>Updates a database that already has customers. It has a database of its own, which it deletes.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class MigrationIntegrationTests
{
    private const string Password = "Test-only-1";

    [SqlServerFact]
    public async Task CustomersFromBeforeNames_AreKeptAndCanStillSignIn()
    {
        var name = "LoanSource_Tests_" + Guid.NewGuid().ToString("N");
        await using var before = CreateApplication(name, updateOnStartup: false);
        try
        {
            await using (var scope = before.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await context.GetService<IMigrator>().MigrateAsync("InitialCreate");
                await AddCustomerAsync(scope.ServiceProvider, RoleNames.Borrower);
                await AddCustomerAsync(scope.ServiceProvider, RoleNames.Investor);

                // The entities already have the names, so these rows are written as the earlier version wrote them.
                await context.Database.ExecuteSqlAsync(
                    $"INSERT BorrowerProfiles (UserId, UpdatedAtUtc) SELECT Id, '2026-01-02' FROM AspNetUsers WHERE Email = {EmailOf(RoleNames.Borrower)}");
                await context.Database.ExecuteSqlAsync(
                    $"INSERT InvestorProfiles (UserId, UpdatedAtUtc) SELECT Id, '2026-01-02' FROM AspNetUsers WHERE Email = {EmailOf(RoleNames.Investor)}");
            }

            // Starting the application applies the migrations that are missing.
            await using var after = CreateApplication(name, updateOnStartup: true);
            await using (var scope = after.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                Assert.Empty(await context.Database.GetPendingMigrationsAsync());

                var borrower = await context.BorrowerProfiles.SingleAsync();
                var investor = await context.InvestorProfiles.SingleAsync();
                Assert.Equal((null, null), (borrower.FirstName, borrower.LastName));
                Assert.Equal((null, null), (investor.FirstName, investor.LastName));
                Assert.Equal(new DateTime(2026, 1, 2), borrower.UpdatedAtUtc);
                Assert.Equal(new DateTime(2026, 1, 2), investor.UpdatedAtUtc);
            }

            await AssertCanUseAsync(after, RoleNames.Borrower, "/Borrowers");
            await AssertCanUseAsync(after, RoleNames.Investor, "/Investors");
        }
        finally
        {
            await using var scope = before.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;

            // Never delete anything but the database that this test created.
            Assert.Equal(name, database.GetDbConnection().Database);
            await database.EnsureDeletedAsync();
        }
    }

    private static WebApplicationFactory<Program> CreateApplication(string database, bool updateOnStartup) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", TestSqlServer.ConnectionStringFor(database));
            builder.UseSetting("Database:UpdateOnStartup", updateOnStartup.ToString());
        });

    private static string EmailOf(string role) => $"{role.ToLowerInvariant()}@example.com";

    private static async Task AddCustomerAsync(IServiceProvider services, string role)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = EmailOf(role), Email = EmailOf(role), EmailConfirmed = true };

        Assert.True((await services.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(new IdentityRole(role))).Succeeded);
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
    }

    private static async Task AssertCanUseAsync(WebApplicationFactory<Program> application, string role, string page)
    {
        using var browser = new SignInBrowser(application);
        using var signedIn = await browser.SignInAsync(EmailOf(role), Password);

        Assert.Equal("/", SignInBrowser.RedirectOf(signedIn));
        Assert.Contains(EmailOf(role), await browser.GetHtmlAsync("/"));
        Assert.Contains(EmailOf(role), await browser.GetHtmlAsync(page));
    }
}

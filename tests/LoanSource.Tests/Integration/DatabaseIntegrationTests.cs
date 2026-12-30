using System.Net;
using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>Checks the tables and the profiles in a real SQL Server database.</summary>
[Collection(DatabaseCollection.Name)]
public class DatabaseIntegrationTests(TestDatabase database)
{
    // SQL Server's error numbers.
    private const int DuplicateKey = 2627;
    private const int BrokenRelationship = 547;

    [SqlServerFact]
    public async Task Startup_AppliesEveryMigration()
    {
        var (all, applied, tables) = await database.RunAsync(async services =>
        {
            var db = services.GetRequiredService<ApplicationDbContext>().Database;
            return (
                db.GetMigrations().ToList(),
                (await db.GetAppliedMigrationsAsync()).ToList(),
                await db.SqlQuery<string>($"SELECT name AS Value FROM sys.tables").ToListAsync());
        });

        Assert.NotEmpty(all);
        Assert.Equal(all, applied);
        Assert.Contains("AspNetUsers", tables);
        Assert.Contains("BorrowerProfiles", tables);
        Assert.Contains("InvestorProfiles", tables);
    }

    [SqlServerFact]
    public async Task ReadinessCheck_IsHealthy()
    {
        using var client = database.Application.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [SqlServerFact]
    public async Task Profiles_AreSavedAndReadBack()
    {
        var borrowerId = await database.AddUserAsync();
        var investorId = await database.AddUserAsync();
        var changed = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

        await database.RunAsync(services =>
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            context.Add(new BorrowerProfile { UserId = borrowerId, UpdatedAtUtc = changed });
            context.Add(new InvestorProfile { UserId = investorId });
            return context.SaveChangesAsync();
        });

        // Reads with a new context, so the values come from the database.
        var (borrower, investor, serverTime) = await database.RunAsync(async services =>
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            return (
                await context.BorrowerProfiles.SingleAsync(profile => profile.UserId == borrowerId),
                await context.InvestorProfiles.SingleAsync(profile => profile.UserId == investorId),
                await context.Database.SqlQuery<DateTime>($"SELECT SYSUTCDATETIME() AS Value").SingleAsync());
        });

        Assert.Equal(changed, borrower.UpdatedAtUtc);
        Assert.Null(investor.UpdatedAtUtc);
        // The database sets these. The server's own clock is used, because it can differ from this machine's.
        Assert.Equal(serverTime, borrower.CreatedAtUtc, TimeSpan.FromMinutes(1));
        Assert.Equal(serverTime, investor.CreatedAtUtc, TimeSpan.FromMinutes(1));
    }

    [SqlServerFact]
    public Task Borrower_FollowsTheProfileRules() =>
        CheckProfileRulesAsync(userId => new BorrowerProfile { UserId = userId });

    [SqlServerFact]
    public Task Investor_FollowsTheProfileRules() =>
        CheckProfileRulesAsync(userId => new InvestorProfile { UserId = userId });

    private async Task CheckProfileRulesAsync(Func<string, object> newProfile)
    {
        var userId = await database.AddUserAsync();
        await database.RunAsync(services =>
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            context.Add(newProfile(userId));
            return context.SaveChangesAsync();
        });

        // A user cannot have a second profile of the same type.
        Assert.Equal(DuplicateKey, await database.RefusedAsync(context =>
        {
            context.Add(newProfile(userId));
            return Task.CompletedTask;
        }));

        // A profile needs a user that exists.
        Assert.Equal(BrokenRelationship, await database.RefusedAsync(context =>
        {
            context.Add(newProfile("no-such-user"));
            return Task.CompletedTask;
        }));

        // A user cannot be deleted while the profile exists.
        Assert.Equal(BrokenRelationship, await database.RefusedAsync(async context =>
            context.Remove(await context.Users.SingleAsync(user => user.Id == userId))));
    }
}

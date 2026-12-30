using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>Checks the committed migrations. This test does not need a SQL Server.</summary>
public class MigrationTests
{
    [Fact]
    public void Migrations_AreUpToDateWithTheEntities()
    {
        // Uses the real application's context, because Identity's options affect its tables.
        using var factory = new WebApplicationFactory<Program>();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;

        Assert.False(
            database.HasPendingModelChanges(),
            "An entity or its mapping changed without a migration. Add one as described in Docs/Database.md.");
    }
}

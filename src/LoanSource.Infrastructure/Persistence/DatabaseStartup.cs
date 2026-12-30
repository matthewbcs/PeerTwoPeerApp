using LoanSource.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Persistence;

public static class DatabaseStartup
{
    /// <summary>
    /// Creates the database if it does not exist, applies the migrations it does not have yet, and adds any
    /// missing roles. Existing data is kept. For development only: on a server, these are applied on purpose,
    /// not when the site starts.
    /// </summary>
    public static async Task UpdateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ApplicationDbContext>>();

        // Only signing in needs the database so far, so a failure is logged and the application still starts. That lets a
        // developer without SQL Server run it.
        try
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The database could not be created or updated. See Docs/Database.md");

            // The roles need the tables.
            return;
        }

        try
        {
            await scope.ServiceProvider.GetRequiredService<RoleSeeder>().SeedAsync();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The roles could not be created. See Docs/Identity.md");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Persistence;

public static class DatabaseStartup
{
    /// <summary>
    /// Creates the database if it does not exist and applies the migrations it does not have yet. Existing data
    /// is kept. For development only: on a server, migrations are applied on purpose, not when the site starts.
    /// </summary>
    public static async Task UpdateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<ApplicationDbContext>>();

        try
        {
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        }
        catch (Exception exception)
        {
            // No page needs the database yet, so a developer without SQL Server can still run the application.
            logger.LogError(exception, "The database could not be created or updated. See Docs/Database.md");
        }
    }
}

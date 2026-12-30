using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LoanSource.Infrastructure.Persistence;

/// <summary>
/// Checks that the application can connect to its database and run a query. If it cannot, the exception goes to
/// the health check service, which logs it and reports the check as unhealthy.
/// </summary>
/// <remarks>
/// EF Core's own check, AddDbContextCheck, needs a context before it starts. With a missing connection string, the
/// request then fails with an error page instead of reporting unhealthy. It also hides why a connection failed.
/// </remarks>
internal sealed class DatabaseHealthCheck(IServiceProvider services) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var database = services.GetRequiredService<ApplicationDbContext>().Database;

        // An open connection can come from the pool after the server has gone, so this also runs a query. It does
        // not use EF Core to run it, because EF Core would write a log entry for every request.
        await database.OpenConnectionAsync(cancellationToken);
        await using var command = database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}

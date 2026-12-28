using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers implementations that reach outside the application, such as the system clock.
    /// Persistence and external providers belong here when they are added.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}

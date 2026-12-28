using LoanSource.Application.SystemInformation;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Application;

public static class DependencyInjection
{
    /// <summary>Registers use cases and application services.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ISystemInfoService, SystemInfoService>();

        return services;
    }
}

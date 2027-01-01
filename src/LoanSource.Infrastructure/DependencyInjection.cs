using LoanSource.Application.Accounts;
using LoanSource.Application.Customers;
using LoanSource.Application.Email;
using LoanSource.Infrastructure.Customers;
using LoanSource.Infrastructure.Email;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The name under <c>ConnectionStrings</c>. It is the same in every environment.</summary>
    public const string ConnectionStringName = "DefaultConnection";

    /// <summary>
    /// Registers implementations that reach outside the application, such as the database, user accounts,
    /// email and the system clock.
    /// External providers belong here when they are added.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        // This runs when a context is first needed, not at startup. Nothing connects until a query runs.
        services.AddDbContext<ApplicationDbContext>((provider, options) =>
            options.UseSqlServer(GetConnectionString(provider.GetRequiredService<IConfiguration>())));

        // Identity's defaults cover password rules, lockout, password hashing and the sign-in cookie.
        // The rules set here are the ones that differ from them. See Docs/Identity.md.
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email address. Identity's default refuses some, such as o'brien@example.com.
                options.User.AllowedUserNameCharacters = "";
                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<RoleSeeder>();
        services.AddScoped<IAccountRegistration, AccountRegistration>();

        services.AddScoped<ICustomerSearch, CustomerSearch>();

        services.AddScoped<IEmailConfirmation, EmailConfirmation>();
        services.AddScoped<IPasswordReset, PasswordReset>();
        services.AddSingleton<AccountEmailQueue>();
        services.AddHostedService<AccountEmailWorker>();
        services.AddMemoryCache();

        // Checked when an email is sent, not at startup, so the application runs without an email provider.
        services.AddOptions<SmtpOptions>()
            .BindConfiguration(SmtpOptions.SectionName)
            .ValidateDataAnnotations();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        // The timeout keeps the answer quick when the server does not respond. See Docs/HealthChecks.md.
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>(
            "database", tags: [HealthCheckTags.Ready], timeout: TimeSpan.FromSeconds(5));

        return services;
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{ConnectionStringName} is missing. Set it in User Secrets on your own machine, " +
                $"or in the ConnectionStrings__{ConnectionStringName} environment variable on a server. " +
                "See Docs/Configuration.md.");
        }

        return connectionString;
    }
}

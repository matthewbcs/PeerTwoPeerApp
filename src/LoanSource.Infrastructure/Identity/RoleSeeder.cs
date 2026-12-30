using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

/// <summary>Creates the roles in <see cref="RoleNames"/> that do not exist yet. It never creates a user.</summary>
public class RoleSeeder(RoleManager<IdentityRole> roleManager, ILogger<RoleSeeder> logger)
{
    /// <summary>Safe to run again. Existing roles are left as they are.</summary>
    /// <exception cref="InvalidOperationException">Identity refused to create a role.</exception>
    public async Task SeedAsync()
    {
        foreach (var role in RoleNames.All)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole(role));

            // Identity reports most problems in its result instead of throwing.
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"The role {role} could not be created. {result}");
            }

            logger.LogInformation("Created the role {Role}", role);
        }
    }
}

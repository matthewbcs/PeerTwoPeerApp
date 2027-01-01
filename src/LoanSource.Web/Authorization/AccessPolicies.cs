using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Authorization;

namespace LoanSource.Web.Authorization;

/// <summary>
/// The access rules for pages. Put one on a controller with <c>[Authorize(AccessPolicies.Admin)]</c>. The sidebar
/// uses the same rules to decide which links to show. See Docs/Identity.md.
/// </summary>
public static class AccessPolicies
{
    /// <summary>Pages for borrowers. Investors cannot open them.</summary>
    public const string Borrower = "BorrowerPages";

    /// <summary>Pages for investors. Borrowers cannot open them.</summary>
    public const string Investor = "InvestorPages";

    /// <summary>Pages that borrowers and investors both use.</summary>
    public const string Lending = "LendingPages";

    /// <summary>Pages for running the platform.</summary>
    public const string Admin = "AdminPages";

    public static IServiceCollection AddAccessPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            // Admins can open every page. Each rule lists them, so that this can change for one rule at a time.
            .AddPolicy(Borrower, policy => policy.RequireRole(RoleNames.Borrower, RoleNames.Admin))
            .AddPolicy(Investor, policy => policy.RequireRole(RoleNames.Investor, RoleNames.Admin))
            .AddPolicy(Lending, policy => policy.RequireRole(RoleNames.Borrower, RoleNames.Investor, RoleNames.Admin))
            .AddPolicy(Admin, policy => policy.RequireRole(RoleNames.Admin))
            // For everything without a rule of its own, so that a new page is never public by accident.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}

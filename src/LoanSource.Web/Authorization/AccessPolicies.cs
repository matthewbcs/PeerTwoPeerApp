using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Authorization;

namespace LoanSource.Web.Authorization;

/// <summary>
/// The access rules for pages. Put one on a controller with <c>[Authorize(AccessPolicies.Admin)]</c>. The sidebar
/// uses the same rules to decide which links to show. See Docs/Identity.md.
/// </summary>
public static class AccessPolicies
{
    /// <summary>Pages for borrowers. Investors and admins cannot open them.</summary>
    public const string Borrower = "BorrowerPages";

    /// <summary>Pages for investors. Borrowers and admins cannot open them.</summary>
    public const string Investor = "InvestorPages";

    /// <summary>Pages that borrowers and investors both use. Admins cannot open them.</summary>
    public const string Lending = "LendingPages";

    /// <summary>Pages for running the platform.</summary>
    public const string Admin = "AdminPages";

    /// <summary>
    /// Everything in the customer service area. Separate from <see cref="Admin"/>, so that customer service staff can
    /// get a role of their own later without becoming admins. Only the rule below has to change for that.
    /// </summary>
    public const string CustomerManagement = "CustomerManagement";

    public static IServiceCollection AddAccessPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            // Admins are left out of the first three on purpose. Their work belongs in the last two.
            .AddPolicy(Borrower, policy => policy.RequireRole(RoleNames.Borrower))
            .AddPolicy(Investor, policy => policy.RequireRole(RoleNames.Investor))
            .AddPolicy(Lending, policy => policy.RequireRole(RoleNames.Borrower, RoleNames.Investor))
            .AddPolicy(Admin, policy => policy.RequireRole(RoleNames.Admin))
            .AddPolicy(CustomerManagement, policy => policy.RequireRole(RoleNames.Admin))
            // For everything without a rule of its own, so that a new page is never public by accident.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}

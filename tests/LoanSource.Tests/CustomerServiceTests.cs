using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using LoanSource.Application.Accounts;
using LoanSource.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>
/// Checks the customer service area and its rule. AuthorizationTests opens its pages as every kind of visitor.
/// </summary>
public class CustomerServiceTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData(RoleNames.Admin, true)]
    [InlineData(RoleNames.Borrower, false)]
    [InlineData(RoleNames.Investor, false)]
    [InlineData(null, false)]
    public async Task CustomerManagement_IsOnlyForAdmins(string? role, bool allowed)
    {
        var identity = new ClaimsIdentity("Test");
        if (role is not null)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }

        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(new ClaimsPrincipal(identity), AccessPolicies.CustomerManagement);

        Assert.Equal(allowed, result.Succeeded);
    }

    /// <summary>Includes actions that are added later, so that none of them can be left unprotected.</summary>
    [Fact]
    public void EveryActionInTheArea_NeedsCustomerManagement()
    {
        var actions = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Select(endpoint => (endpoint.Metadata, Action: endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(endpoint => endpoint.Action?.ControllerTypeInfo.Namespace?.Contains(".Areas.CustomerService") == true)
            .ToList();

        Assert.NotEmpty(actions);
        Assert.All(actions, endpoint =>
        {
            Assert.Equal("CustomerService", endpoint.Action!.RouteValues["area"]);
            Assert.Contains(
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                rule => rule.Policy == AccessPolicies.CustomerManagement);
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        });
    }

    [Theory]
    [InlineData("/CustomerService", "Customer Service", "Overview")]
    [InlineData("/CustomerService/Customers", "Customers", "Customers")]
    public async Task Page_UsesSharedLayoutAndMarksItsPlaceInBothMenus(string url, string title, string menuItem)
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Admin);

        var html = await client.GetStringAsync(url);

        Assert.Contains($"<title>{title} - LoanSource</title>", html);
        Assert.Single(Regex.Matches(html, "<h1"));
        Assert.Contains("Customer Service", TextOfCurrentLink(html, "true"));
        Assert.Equal(menuItem, TextOfCurrentLink(html, "page"));
    }

    [Fact]
    public async Task OldAdminPage_LeadsToTheArea()
    {
        using var admin = factory.CreateClientSignedInAs(RoleNames.Admin);
        using var borrower = factory.CreateClientSignedInAs(RoleNames.Borrower);

        using var moved = await admin.GetAsync("/Admin");
        using var refused = await borrower.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, moved.StatusCode);
        Assert.Equal("/CustomerService", SignInBrowser.RedirectOf(moved));
        Assert.Contains("/Account/AccessDenied", SignInBrowser.RedirectOf(refused));
    }

    private static string TextOfCurrentLink(string html, string value) =>
        Assert.Single(Regex.Matches(html, $"<a[^>]*aria-current=\"{value}\"[^>]*>(.*?)</a>", RegexOptions.Singleline))
            .Groups[1].Value;
}

using System.Net;
using System.Text.RegularExpressions;
using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>Opens every page as every kind of visitor. None of these tests need a SQL Server.</summary>
public class AuthorizationTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    internal static readonly string[] ProtectedPages =
        ["/", "/Borrowers", "/Investors", "/LoanRequests", "/Offers", "/Repayments", "/CustomerService", "/CustomerService/Customers"];

    [Theory]
    [InlineData(RoleNames.Borrower, "/", "/Borrowers", "/LoanRequests", "/Offers", "/Repayments")]
    [InlineData(RoleNames.Investor, "/", "/Investors", "/LoanRequests", "/Offers", "/Repayments")]
    [InlineData(RoleNames.Admin, "/", "/CustomerService", "/CustomerService/Customers")]
    [InlineData(null, "/")]
    public async Task Role_OpensItsOwnPagesAndSeesOnlyTheirLinks(string? role, params string[] allowed)
    {
        using var client = factory.CreateClientSignedInAs(role);

        // Asks for every page directly, whatever the sidebar shows.
        foreach (var page in ProtectedPages)
        {
            using var response = await client.GetAsync(page);
            if (allowed.Contains(page))
            {
                Assert.Equal((page, HttpStatusCode.OK), (page, response.StatusCode));
            }
            else
            {
                Assert.StartsWith("/Account/AccessDenied", PathOf(response));
            }
        }

        var html = await client.GetStringAsync("/");
        var links = Regex.Matches(html, "<a class=\"nav__link\"[^>]*href=\"([^\"]*)\"").Select(match => match.Groups[1].Value);
        // The customer service area has one link here and a menu of its own.
        Assert.Equal(allowed.Where(page => page != "/CustomerService/Customers"), links);
        Assert.Equal(allowed.Contains("/LoanRequests"), html.Contains("class=\"panel__link\""));
    }

    [Fact]
    public async Task Visitor_IsSentToSignInAndBackAgain()
    {
        using var client = CreateVisitor();

        foreach (var page in ProtectedPages.Append("/Dashboard"))
        {
            using var response = await client.GetAsync(page + "?page=2");
            Assert.Equal("/Account/Login?ReturnUrl=" + Uri.EscapeDataString(page + "?page=2"), PathOf(response));
        }
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    [InlineData("/Account/Registered")]
    [InlineData("/Account/ConfirmEmail")]
    [InlineData("/Account/EmailConfirmed")]
    [InlineData("/Account/ResendConfirmation")]
    [InlineData("/Account/ConfirmationSent")]
    [InlineData("/Account/ForgotPassword")]
    [InlineData("/Account/PasswordResetSent")]
    [InlineData("/Account/ResetPassword")]
    [InlineData("/Account/PasswordChanged")]
    [InlineData("/health")]
    [InlineData("/css/site.css")]
    public async Task PublicPage_OpensWithoutSigningIn(string url)
    {
        using var client = CreateVisitor();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Fails when something new becomes public. Only add it here if everyone may see it.</summary>
    [Fact]
    public void OnlyKnownEndpoints_ArePublic()
    {
        var names = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
                ?.ControllerName ?? endpoint.DisplayName)
            .Distinct()
            .Order();

        Assert.Equal(["Account", "Error", "Health checks"], names);
    }

    [Fact]
    public async Task AccessDenied_ExplainsWhatToDo()
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Borrower);

        using var response = await client.GetAsync("/Account/AccessDenied?ReturnUrl=%2FCustomerService");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Your account does not have access", html);
        Assert.Contains("Back to dashboard", html);
        Assert.DoesNotContain("/CustomerService", html);
    }

    private HttpClient CreateVisitor() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>The sign-in cookie redirects to a full address, unlike the pages.</summary>
    private static string PathOf(HttpResponseMessage response) => new Uri(SignInBrowser.RedirectOf(response)).PathAndQuery;
}

using System.Net;
using System.Text.RegularExpressions;
using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LoanSource.Tests;

/// <summary>Requests the real pages, so these fail if a page loses the shared layout or a link goes dead.</summary>
public class AppShellTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("/", "Dashboard", RoleNames.Borrower)]
    [InlineData("/Dashboard", "Dashboard", RoleNames.Borrower)]
    [InlineData("/Borrowers", "Borrowers", RoleNames.Borrower)]
    [InlineData("/Investors", "Investors", RoleNames.Investor)]
    [InlineData("/LoanRequests", "Loan Requests", RoleNames.Borrower)]
    [InlineData("/Offers", "Offers", RoleNames.Borrower)]
    [InlineData("/Repayments", "Repayments", RoleNames.Borrower)]
    public async Task Page_UsesSharedLayoutAndMarksCurrentNavigationItem(string url, string name, string role)
    {
        using var client = factory.CreateClientSignedInAs(role);

        var html = await client.GetStringAsync(url);

        Assert.Contains($"<title>{name} - LoanSource</title>", html);
        Assert.Contains("id=\"sidebar\"", html);
        Assert.Single(Regex.Matches(html, "<h1"));

        var current = Assert.Single(Regex.Matches(html, "<a[^>]*aria-current=\"page\"[^>]*>(.*?)</a>", RegexOptions.Singleline));
        Assert.Contains(name, current.Groups[1].Value);
    }

    [Theory]
    [InlineData("/Borrowers", RoleNames.Borrower)]
    [InlineData("/Investors", RoleNames.Investor)]
    [InlineData("/LoanRequests", RoleNames.Borrower)]
    [InlineData("/Offers", RoleNames.Borrower)]
    [InlineData("/Repayments", RoleNames.Borrower)]
    [InlineData("/CustomerService/Customers", RoleNames.Admin)]
    public async Task PlaceholderPage_SaysItIsNotImplemented(string url, string role)
    {
        using var client = factory.CreateClientSignedInAs(role);

        Assert.Contains("Not implemented yet", await client.GetStringAsync(url));
    }

    [Fact]
    public async Task Dashboard_LabelsSampleData()
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Borrower);

        var html = await client.GetStringAsync("/");

        var sections = Regex.Matches(html, "data-sample").Count;
        Assert.NotEqual(0, sections);
        Assert.Equal(sections, Regex.Matches(html, "class=\"tag\">Sample<").Count);
    }

    [Theory]
    [InlineData(RoleNames.Borrower, "/")]
    [InlineData(RoleNames.Investor, "/")]
    [InlineData(RoleNames.Admin, "/")]
    [InlineData(RoleNames.Admin, "/CustomerService")]
    [InlineData(RoleNames.Admin, "/CustomerService/Customers")]
    public async Task EveryLinkInTheShell_Works(string role, string url)
    {
        using var client = factory.CreateClientSignedInAs(role);
        var html = await client.GetStringAsync(url);

        // A link that leads nowhere has no address at all, so the list below would miss it.
        Assert.DoesNotContain("href=\"\"", html);
        var links = Regex.Matches(html, "(?:href|src)=\"(/[^\"#]*)")
            .Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.NotEmpty(links);
        foreach (var link in links)
        {
            using var response = await client.GetAsync(link);
            Assert.True(response.IsSuccessStatusCode, $"{link} returned {(int)response.StatusCode}");
        }
    }
}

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
    [InlineData("/", "Dashboard")]
    [InlineData("/Dashboard", "Dashboard")]
    [InlineData("/Borrowers", "Borrowers")]
    [InlineData("/Investors", "Investors")]
    [InlineData("/LoanRequests", "Loan Requests")]
    [InlineData("/Offers", "Offers")]
    [InlineData("/Repayments", "Repayments")]
    [InlineData("/Admin", "Admin")]
    public async Task Page_UsesSharedLayoutAndMarksCurrentNavigationItem(string url, string name)
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Admin);

        var html = await client.GetStringAsync(url);

        Assert.Contains($"<title>{name} - LoanSource</title>", html);
        Assert.Contains("id=\"sidebar\"", html);
        Assert.Single(Regex.Matches(html, "<h1"));

        var current = Assert.Single(Regex.Matches(html, "<a[^>]*aria-current=\"page\"[^>]*>(.*?)</a>", RegexOptions.Singleline));
        Assert.Contains(name, current.Groups[1].Value);
    }

    [Theory]
    [InlineData("/Borrowers")]
    [InlineData("/Investors")]
    [InlineData("/LoanRequests")]
    [InlineData("/Offers")]
    [InlineData("/Repayments")]
    [InlineData("/Admin")]
    public async Task PlaceholderPage_SaysItIsNotImplemented(string url)
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Admin);

        Assert.Contains("Not implemented yet", await client.GetStringAsync(url));
    }

    [Fact]
    public async Task Dashboard_LabelsSampleData()
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Admin);

        var html = await client.GetStringAsync("/");

        var sections = Regex.Matches(html, "data-sample").Count;
        Assert.NotEqual(0, sections);
        Assert.Equal(sections, Regex.Matches(html, "class=\"tag\">Sample<").Count);
    }

    [Fact]
    public async Task EveryLinkInTheShell_Works()
    {
        using var client = factory.CreateClientSignedInAs(RoleNames.Admin);
        var html = await client.GetStringAsync("/");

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

using System.Net;
using System.Text.RegularExpressions;
using LoanSource.Application.Accounts;
using LoanSource.Application.Customers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>
/// Checks the customer search page with made-up results, so without a SQL Server. CustomerSearchIntegrationTests
/// checks what the search itself finds.
/// </summary>
public sealed class CustomerSearchPageTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Url = "/CustomerService/Customers";

    private readonly RecordingSearch _search = new();

    [Fact]
    public async Task FirstVisit_ShowsTheFormAndSearchesNothing()
    {
        var html = await GetAsync(Url);

        Assert.Contains("name=\"Search\"", html);
        Assert.DoesNotContain("aria-invalid", html);
        Assert.DoesNotContain("<table", html);
        Assert.Empty(_search.Calls);
    }

    [Theory]
    [InlineData("?Search=", "Enter a name, an email address or a phone number.")]
    [InlineData("?Search=%20%20", "Enter a name, an email address or a phone number.")]
    [InlineData("?Search=%20a%20", "Enter between 2 and 256 characters.")]
    [InlineData("?Search=ann&AccountType=Admin", "The value &#x27;Admin&#x27; is not valid for Account type.")]
    [InlineData("?Search=ann&AccountType=7", "The value &#x27;7&#x27; is invalid.")]
    public async Task InvalidInput_IsExplainedAndNotSearchedFor(string query, string message)
    {
        var html = await GetAsync(Url + query);

        Assert.Contains(message, html);
        Assert.Contains("aria-invalid=\"true\"", html);
        Assert.Empty(_search.Calls);
    }

    [Fact]
    public async Task TooLongInput_IsNotSearchedFor()
    {
        Assert.Contains("Enter between 2 and 256 characters.", await GetAsync($"{Url}?Search={new string('a', 257)}"));
        Assert.Empty(_search.Calls);
    }

    [Theory]
    [InlineData("?Search=%20ann%20", "ann", null, 1)]
    [InlineData("?Search=ann&AccountType=&PageNumber=2", "ann", null, 2)]
    [InlineData("?Search=ann&AccountType=Investor&PageNumber=3", "ann", AccountType.Investor, 3)]
    [InlineData("?Search=ann&PageNumber=two", "ann", null, 1)]
    public async Task ValidInput_IsPassedToTheSearch(string query, string term, AccountType? type, int page)
    {
        await GetAsync(Url + query);

        Assert.Equal((term, type, page), Assert.Single(_search.Calls));
    }

    [Fact]
    public async Task Results_ShowEachCustomerAndEncodeTheirDetails()
    {
        _search.Answer = new CustomerSearchPage(
        [
            new("Ann", "<b>Lee</b>", "ann@example.com", IsBorrower: true, IsInvestor: false),
            new(null, null, "old@example.com", IsBorrower: false, IsInvestor: true),
            new("Bo", null, "bo@example.com", IsBorrower: true, IsInvestor: true)
        ], Total: 3, Page: 1);

        var html = await GetAsync(Url + "?Search=example");

        Assert.Equal(
        [
            "Ann &lt;b&gt;Lee&lt;/b&gt;", "ann@example.com", "Borrower",
            "Not provided", "old@example.com", "Investor",
            "Bo", "bo@example.com", "Borrower and investor"
        ], Regex.Matches(html, "<td>(.*?)</td>").Select(match => match.Groups[1].Value));
        Assert.Contains("3 customers found", html);
        Assert.Contains("Showing 1 to 3", html);
        Assert.DoesNotContain("class=\"pager\"", html);
    }

    [Fact]
    public async Task NoResults_SaysSo() =>
        Assert.Contains("No customers found", await GetAsync(Url + "?Search=nobody"));

    [Theory]
    [InlineData(1, null, 2)]
    [InlineData(2, 1, 3)]
    [InlineData(3, 2, null)]
    public async Task PageLinks_KeepTheSearchAndTheFilter(int page, int? previous, int? next)
    {
        _search.Answer = new CustomerSearchPage(
            [new("Ann", "Lee", "ann@example.com", true, false)], CustomerSearchPage.Size * 2 + 1, page);

        var html = await GetAsync($"{Url}?Search=a%26b&AccountType=Borrower&PageNumber={page}");

        Assert.Contains($"Page {page} of 3", html);
        Assert.Equal(LinkTo(previous), LinkWith("prev"));
        Assert.Equal(LinkTo(next), LinkWith("next"));

        string? LinkTo(int? number) =>
            number is null ? null : $"{Url}?Search=a%26b&AccountType=Borrower&PageNumber={number}";

        string? LinkWith(string rel) =>
            Regex.Match(html, $"<a rel=\"{rel}\" href=\"([^\"]*)\"") is { Success: true } link
                ? WebUtility.HtmlDecode(link.Groups[1].Value)
                : null;
    }

    [Theory]
    [InlineData(RoleNames.Borrower)]
    [InlineData(RoleNames.Investor)]
    [InlineData(null)]
    public async Task OtherRoles_CannotSearch(string? role)
    {
        using var client = CreateFactory().CreateClientSignedInAs(role);

        using var response = await client.GetAsync(Url + "?Search=ann");

        Assert.Contains("/Account/AccessDenied", SignInBrowser.RedirectOf(response));
        Assert.Empty(_search.Calls);
    }

    [Fact]
    public async Task Visitor_CannotSearch()
    {
        using var client = CreateFactory().CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(Url + "?Search=ann");

        Assert.Contains("/Account/Login", SignInBrowser.RedirectOf(response));
        Assert.Empty(_search.Calls);
    }

    private async Task<string> GetAsync(string url)
    {
        using var client = CreateFactory().CreateClientSignedInAs(RoleNames.Admin);
        return await client.GetStringAsync(url);
    }

    private WebApplicationFactory<Program> CreateFactory() => factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<ICustomerSearch>(_search)));

    private sealed class RecordingSearch : ICustomerSearch
    {
        public List<(string Term, AccountType? Type, int Page)> Calls { get; } = [];

        public CustomerSearchPage Answer { get; set; } = new([], 0, 1);

        public Task<CustomerSearchPage> SearchAsync(
            string term, AccountType? accountType, int page, CancellationToken cancellationToken = default)
        {
            Calls.Add((term, accountType, page));
            return Task.FromResult(Answer);
        }
    }
}

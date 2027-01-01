using System.Net;
using LoanSource.Application.Accounts;
using LoanSource.Domain.Profiles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>
/// Checks the registration page. Saving the account is replaced, so none of these tests need a SQL Server.
/// RegistrationIntegrationTests covers the saving.
/// </summary>
public sealed class RegistrationTests : IDisposable
{
    private const string Email = "someone@example.com";
    private const string Password = "Test-only-1";

    private readonly FakeRegistration _registration = new();
    private readonly FakeConfirmation _confirmation = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly SignInBrowser _browser;

    public RegistrationTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountRegistration>(_registration);
                services.AddSingleton<IEmailConfirmation>(_confirmation);
            }));
        _browser = new SignInBrowser(_factory);
    }

    public void Dispose()
    {
        _browser.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task SignInAndRegistration_LinkToEachOther()
    {
        Assert.Contains("href=\"/Account/Register\"", await _browser.GetHtmlAsync("/Account/Login"));
        Assert.Contains("href=\"/Account/Login\"", await _browser.GetHtmlAsync("/Account/Register"));
    }

    [Theory]
    [InlineData("Borrower", AccountType.Borrower)]
    [InlineData("Investor", AccountType.Investor)]
    public async Task ValidForm_RegistersTheChosenType(string choice, AccountType expected)
    {
        using var response = await _browser.RegisterAsync(choice, Email, Password);

        Assert.Equal("/Account/Registered", SignInBrowser.RedirectOf(response));
        Assert.Contains("Confirm your email address", await _browser.GetHtmlAsync("/Account/Registered"));
        Assert.Equal(
            (expected, Email, Password, SignInBrowser.FirstName, SignInBrowser.LastName),
            Assert.Single(_registration.Calls));
        Assert.Equal((Email, "http://localhost/Account/ConfirmEmail"), Assert.Single(_confirmation.Queued));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("2")]
    [InlineData("")]
    public async Task OtherAccountTypes_AreRefused(string choice)
    {
        using var response = await _browser.RegisterAsync(choice, Email, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(_registration.Calls);
    }

    [Theory]
    [InlineData("", "", "", "Enter your email address.", "Enter a password.", "Enter the password again.")]
    [InlineData("someone", Password, Password, "Enter an email address, such as name@example.com.")]
    [InlineData(Email, Password, "Other-1", "The passwords do not match.")]
    public async Task InvalidForm_SaysWhatToFix(string email, string password, string confirm, params string[] messages)
    {
        using var response = await _browser.RegisterAsync("Borrower", email, password, confirm);
        var html = await response.Content.ReadAsStringAsync();

        Assert.All(messages, message => Assert.Contains(message, html));
        Assert.DoesNotContain(Password, html);
        Assert.Empty(_registration.Calls);
    }

    [Theory]
    [InlineData("Borrower", "", "", "Enter your first name.", "Enter your last name.")]
    [InlineData("Investor", "", "", "Enter your first name.", "Enter your last name.")]
    [InlineData("Borrower", "   ", "Smith", "Enter your first name.")]
    [InlineData("Investor", "Ann", "   ", "Enter your last name.")]
    public async Task MissingName_IsRefused(string choice, string firstName, string lastName, params string[] messages)
    {
        using var response = await _browser.RegisterAsync(choice, Email, Password, null, firstName, lastName);
        var html = await response.Content.ReadAsStringAsync();

        Assert.All(messages, message => Assert.Contains(message, html));
        Assert.Empty(_registration.Calls);
    }

    [Fact]
    public async Task NameLength_IsLimitedToWhatTheDatabaseKeeps()
    {
        var longest = new string('a', PersonName.MaxLength);

        using var refused = await _browser.RegisterAsync("Borrower", Email, Password, null, longest + "a", longest + "a");
        var html = await refused.Content.ReadAsStringAsync();
        Assert.Contains("Enter a first name with at most 100 characters.", html);
        Assert.Contains("Enter a last name with at most 100 characters.", html);
        Assert.Empty(_registration.Calls);

        using var accepted = await _browser.RegisterAsync("Borrower", Email, Password, null, longest, longest);
        Assert.Single(_registration.Calls);
    }

    [Fact]
    public async Task EmailInUse_GetsTheSameAnswerAsANewOne()
    {
        _registration.Result = new RegistrationResult(RegistrationStatus.EmailInUse);

        using var response = await _browser.RegisterAsync("Borrower", Email, Password);

        Assert.Equal("/Account/Registered", SignInBrowser.RedirectOf(response));
        // Also the same work. Whether an email is sent is decided later, where the visitor cannot notice it.
        Assert.Single(_confirmation.Queued);
    }

    [Fact]
    public async Task RejectedPassword_ShowsEveryReason()
    {
        _registration.Result = new RegistrationResult(RegistrationStatus.PasswordRejected, ["Too short.", "Needs a digit."]);

        using var response = await _browser.RegisterAsync("Investor", Email, "weak");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Too short. Needs a digit.", html);
        // The choice, the names and the address are kept. The password is not sent back.
        Assert.Matches("value=\"Investor\"[^>]*checked|checked[^>]*value=\"Investor\"", html);
        Assert.Contains(SignInBrowser.FirstName, html);
        Assert.Contains(SignInBrowser.LastName, html);
        Assert.Contains(Email, html);
        Assert.DoesNotContain("weak", html);
        Assert.Empty(_confirmation.Queued);
    }

    [Fact]
    public async Task FormWithoutAToken_ChangesNothing()
    {
        using var response = await _browser.Client.PostAsync("/Account/Register",
            new FormUrlEncodedContent([new("AccountType", "Borrower"), new("FirstName", "Ann"), new("LastName", "Smith"), new("Email", Email),
                new("Password", Password), new("ConfirmPassword", Password)]));

        Assert.Equal("/Account/Register", SignInBrowser.RedirectOf(response));
        Assert.Empty(_registration.Calls);
    }

    private sealed class FakeConfirmation : IEmailConfirmation
    {
        public List<(string, string)> Queued { get; } = [];

        public void QueueEmail(string email, Uri confirmationPage) => Queued.Add((email, confirmationPage.ToString()));

        public Task<bool> ConfirmAsync(string? userId, string? token) => throw new NotSupportedException();
    }

    private sealed class FakeRegistration : IAccountRegistration
    {
        public List<(AccountType, string, string, string, string)> Calls { get; } = [];

        public RegistrationResult Result { get; set; } = new(RegistrationStatus.Created);

        public Task<RegistrationResult> RegisterAsync(
            AccountType accountType, string email, string password, string firstName, string lastName,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((accountType, email, password, firstName, lastName));
            return Task.FromResult(Result);
        }
    }
}

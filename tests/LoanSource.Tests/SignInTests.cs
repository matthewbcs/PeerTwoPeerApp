using System.Net;
using LoanSource.Infrastructure.Identity;
using LoanSource.Web.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests;

/// <summary>
/// Signs in and out through the real pages. The accounts are kept in memory, so none of these tests need a SQL
/// Server.
/// </summary>
public sealed class SignInTests : IAsyncLifetime
{
    private const string Email = "someone@example.com";
    private const string Password = "Test-only-1";

    private readonly WebApplicationFactory<Program> _factory;

    public SignInTests() =>
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=SignIn");
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IUserStore<ApplicationUser>>(new InMemoryUserStore()));
        });

    public Task InitializeAsync() => WithUsersAsync(async users =>
    {
        var user = new ApplicationUser { UserName = Email, Email = Email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
    });

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task ValidAccount_IsSignedInAndSentToTheDashboard()
    {
        using var browser = new SignInBrowser(_factory);

        Assert.Contains("href=\"/Account/Login\"", await browser.GetHtmlAsync("/"));
        using var response = await browser.SignInAsync(Email, Password);

        Assert.Equal("/", SignInBrowser.RedirectOf(response));
        Assert.DoesNotContain("expires", SignInBrowser.SessionCookieOf(response), StringComparison.OrdinalIgnoreCase);
        var html = await browser.GetHtmlAsync("/");
        Assert.Contains(Email, html);
        Assert.Contains("Sign out", html);
        Assert.DoesNotContain("href=\"/Account/Login\"", html);
    }

    [Theory]
    [InlineData("/Offers?page=2", "/Offers?page=2")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("//evil.example/", "/")]
    [InlineData("/\\evil.example/", "/")]
    [InlineData("javascript:alert(1)", "/")]
    public async Task ReturnUrl_IsOnlyFollowedOnThisSite(string returnUrl, string expected)
    {
        using var browser = new SignInBrowser(_factory);

        using var signedIn = await browser.SignInAsync(Email, Password, returnUrl);
        Assert.Equal(expected, SignInBrowser.RedirectOf(signedIn));

        // Opening the sign-in page again goes straight on.
        using var again = await browser.Client.GetAsync(SignInBrowser.LoginUrl(returnUrl));
        Assert.Equal(expected, SignInBrowser.RedirectOf(again));
    }

    [Fact]
    public async Task EveryFailure_GetsTheSameAnswer()
    {
        const string locked = "locked@example.com";
        const string noPassword = "no-password@example.com";
        const string unconfirmed = "unconfirmed@example.com";
        await WithUsersAsync(async users =>
        {
            var user = new ApplicationUser { UserName = locked, Email = locked, EmailConfirmed = true };
            await users.CreateAsync(user, Password);
            await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(5));
            await users.CreateAsync(new ApplicationUser { UserName = noPassword, Email = noPassword, EmailConfirmed = true });
            await users.CreateAsync(new ApplicationUser { UserName = unconfirmed, Email = unconfirmed }, Password);
        });

        var wrongPassword = await FailAsync(Email, "Wrong-1");

        Assert.Contains(AccountController.SignInFailed, wrongPassword);
        Assert.Equal(wrongPassword, await FailAsync("nobody@example.com", Password));
        Assert.Equal(wrongPassword, await FailAsync(locked, Password));
        Assert.Equal(wrongPassword, await FailAsync(noPassword, Password));
        Assert.Equal(wrongPassword, await FailAsync(unconfirmed, Password));

        // Returns the page without the values that differ in every request.
        async Task<string> FailAsync(string email, string password)
        {
            using var browser = new SignInBrowser(_factory);
            using var response = await browser.SignInAsync(email, password);
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain(password, html);
            return html.Replace(email, "").Replace(SignInBrowser.TokenIn(html), "");
        }
    }

    [Fact]
    public async Task FiveWrongPasswords_LockTheAccount()
    {
        using var browser = new SignInBrowser(_factory);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await browser.SignInAsync(Email, "Wrong-1");
            Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        }

        using var right = await browser.SignInAsync(Email, Password);

        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
    }

    [Theory]
    [InlineData("", "", "Enter your email address.", "Enter your password.")]
    [InlineData("someone", "x", "Enter an email address, such as name@example.com.")]
    public async Task InvalidForm_SaysWhatToFix(string email, string password, params string[] messages)
    {
        using var browser = new SignInBrowser(_factory);

        using var response = await browser.SignInAsync(email, password);
        var html = await response.Content.ReadAsStringAsync();

        Assert.All(messages, message => Assert.Contains(message, html));
        Assert.DoesNotContain(AccountController.SignInFailed, html);
    }

    [Fact]
    public async Task SignOut_EndsTheSession()
    {
        using var browser = new SignInBrowser(_factory);
        using var signedIn = await browser.SignInAsync(Email, Password);

        using var response = await browser.SignOutAsync();

        Assert.Equal("/Account/Login", SignInBrowser.RedirectOf(response));
        Assert.DoesNotContain(Email, await browser.GetHtmlAsync("/"));
    }

    [Fact]
    public async Task SignOut_IsNotALink()
    {
        using var browser = new SignInBrowser(_factory);
        using var signedIn = await browser.SignInAsync(Email, Password);

        using var response = await browser.Client.GetAsync("/Account/Logout");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains(Email, await browser.GetHtmlAsync("/"));
    }

    [Fact]
    public async Task FormWithoutAToken_ChangesNothing()
    {
        using var browser = new SignInBrowser(_factory);

        using var signIn = await browser.Client.PostAsync("/Account/Login",
            new FormUrlEncodedContent([new("Email", Email), new("Password", Password)]));
        Assert.Equal("/Account/Login", SignInBrowser.RedirectOf(signIn));
        Assert.DoesNotContain(Email, await browser.GetHtmlAsync("/"));

        using var signedIn = await browser.SignInAsync(Email, Password);
        using var signOut = await browser.Client.PostAsync("/Account/Logout", null);
        Assert.Contains(Email, await browser.GetHtmlAsync("/"));
    }

    /// <summary>The check is on for every controller, not only for the sign-in pages.</summary>
    [Fact]
    public async Task OtherPages_AlsoNeedAToken()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsync("/Offers", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task WithUsersAsync(Func<UserManager<ApplicationUser>, Task> action)
    {
        using var scope = _factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>());
    }

    /// <summary>The parts of a user store that signing in needs.</summary>
    private sealed class InMemoryUserStore :
        IUserPasswordStore<ApplicationUser>, IUserEmailStore<ApplicationUser>, IUserLockoutStore<ApplicationUser>
    {
        private readonly List<ApplicationUser> _users = [];

        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            _users.Add(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(_users.SingleOrDefault(user => user.Id == userId));

        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
            Task.FromResult(_users.SingleOrDefault(user => user.NormalizedUserName == normalizedUserName));

        public Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(_users.SingleOrDefault(user => user.NormalizedEmail == normalizedEmail));

        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.Id);

        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.UserName);

        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.NormalizedUserName);

        public Task<string?> GetEmailAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.Email);

        public Task<string?> GetNormalizedEmailAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.NormalizedEmail);

        public Task<bool> GetEmailConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.EmailConfirmed);

        public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.PasswordHash);

        public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.PasswordHash is not null);

        public Task<DateTimeOffset?> GetLockoutEndDateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.LockoutEnd);

        public Task<int> GetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.AccessFailedCount);

        public Task<bool> GetLockoutEnabledAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.LockoutEnabled);

        public Task<int> IncrementAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(++user.AccessFailedCount);

        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken) =>
            Set(() => user.UserName = userName);

        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? name, CancellationToken cancellationToken) =>
            Set(() => user.NormalizedUserName = name);

        public Task SetEmailAsync(ApplicationUser user, string? email, CancellationToken cancellationToken) =>
            Set(() => user.Email = email);

        public Task SetNormalizedEmailAsync(ApplicationUser user, string? email, CancellationToken cancellationToken) =>
            Set(() => user.NormalizedEmail = email);

        public Task SetEmailConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken) =>
            Set(() => user.EmailConfirmed = confirmed);

        public Task SetPasswordHashAsync(ApplicationUser user, string? hash, CancellationToken cancellationToken) =>
            Set(() => user.PasswordHash = hash);

        public Task SetLockoutEndDateAsync(ApplicationUser user, DateTimeOffset? end, CancellationToken cancellationToken) =>
            Set(() => user.LockoutEnd = end);

        public Task SetLockoutEnabledAsync(ApplicationUser user, bool enabled, CancellationToken cancellationToken) =>
            Set(() => user.LockoutEnabled = enabled);

        public Task ResetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Set(() => user.AccessFailedCount = 0);

        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Dispose()
        {
        }

        private static Task Set(Action change)
        {
            change();
            return Task.CompletedTask;
        }
    }
}

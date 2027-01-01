using System.Net;
using LoanSource.Application.Accounts;
using LoanSource.Application.Email;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using LoanSource.Tests.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LoanSource.Tests.Integration;

/// <summary>
/// Checks what each kind of account can do, and that refused links and sign-ins change nothing, in a real SQL
/// Server database. RegistrationIntegrationTests covers the same steps when they succeed.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class AccountAccessIntegrationTests(TestDatabase database)
{
    private const string Password = "Test-only-1";
    private const string NewPassword = "New-pass-2";
    private const string LinkFailed = "This link does not work";

    /// <summary>The other tests here are only safe while this passes.</summary>
    [SqlServerFact]
    public async Task Application_UsesOnlyTheTestDatabaseAndTestEmails()
    {
        var (name, sender) = await database.RunAsync(async services => (
            await services.GetRequiredService<ApplicationDbContext>().Database
                .SqlQuery<string>($"SELECT DB_NAME() AS Value").SingleAsync(),
            services.GetRequiredService<IEmailSender>()));

        Assert.StartsWith("LoanSource_Tests_", name);
        Assert.Same(database.Emails, sender);
    }

    [SqlServerTheory]
    [InlineData(RoleNames.Borrower, "/", "/Borrowers", "/LoanRequests", "/Offers", "/Repayments")]
    [InlineData(RoleNames.Investor, "/", "/Investors", "/LoanRequests", "/Offers", "/Repayments")]
    [InlineData(RoleNames.Admin, "/", "/CustomerService", "/CustomerService/Customers")]
    public async Task Account_OpensOnlyItsOwnPagesWhileSignedIn(string role, params string[] allowed)
    {
        using var browser = new SignInBrowser(database.Application);
        var email = role == RoleNames.Admin
            ? (await AddAccountAsync(role: role)).Email
            : await RegisterAndConfirmAsync(browser, role);
        await AssertEveryPageNeedsSignInAsync(browser);

        using var signedIn = await browser.SignInAsync(email, Password);

        Assert.Equal("/", SignInBrowser.RedirectOf(signedIn));
        foreach (var page in AuthorizationTests.ProtectedPages)
        {
            using var response = await browser.Client.GetAsync(page);
            if (allowed.Contains(page))
            {
                Assert.Equal((page, HttpStatusCode.OK), (page, response.StatusCode));

                // Real names are private. Every customer that the tests register has these.
                var html = await response.Content.ReadAsStringAsync();
                Assert.DoesNotContain(SignInBrowser.FirstName, html);
                Assert.DoesNotContain(SignInBrowser.LastName, html);
            }
            else
            {
                Assert.Contains("/Account/AccessDenied", SignInBrowser.RedirectOf(response));
            }
        }

        using var signedOut = await browser.SignOutAsync();
        await AssertEveryPageNeedsSignInAsync(browser);
    }

    [SqlServerFact]
    public async Task UnconfirmedAccount_CannotSignInOrResetItsPassword()
    {
        var unconfirmed = await AddAccountAsync(isConfirmed: false);
        var confirmed = await AddAccountAsync();
        using var browser = new SignInBrowser(database.Application);

        using var refused = await browser.SignInAsync(unconfirmed.Email, Password);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        await AssertEveryPageNeedsSignInAsync(browser);

        using var first = await browser.ForgotPasswordAsync(unconfirmed.Email);
        using var second = await browser.ForgotPasswordAsync(confirmed.Email);

        // Requests are handled in order, so the first is done by the time the second email arrives.
        await database.Emails.WaitForAsync(confirmed.Email);
        Assert.DoesNotContain(database.Emails.Sent, message => message.To == unconfirmed.Email);
    }

    [SqlServerFact]
    public async Task FiveWrongPasswords_LockTheSavedAccount()
    {
        var account = await AddAccountAsync();
        using var browser = new SignInBrowser(database.Application);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await browser.SignInAsync(account.Email, "Wrong-1");
        }

        using var right = await browser.SignInAsync(account.Email, Password);

        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        await browser.AssertSignedOutAsync();
        Assert.True((await FindAsync(account.Id)).LockoutEnd > DateTimeOffset.UtcNow);
    }

    [SqlServerFact]
    public async Task ChangedConfirmationLinks_ConfirmNothing()
    {
        var account = await AddAccountAsync(isConfirmed: false);
        var other = await AddAccountAsync(isConfirmed: false);
        using var browser = new SignInBrowser(database.Application);
        var link = await RequestConfirmationAsync(browser, account.Email);

        foreach (var changed in new[] { link.Replace(account.Id, other.Id), link.Replace(account.Id, "unknown"), link[..^8] })
        {
            Assert.NotEqual(link, changed);
            using var response = await browser.ConfirmEmailAsync(new Uri(changed));
            Assert.Contains(LinkFailed, await response.Content.ReadAsStringAsync());
        }

        Assert.False((await FindAsync(account.Id)).EmailConfirmed);
        Assert.False((await FindAsync(other.Id)).EmailConfirmed);

        // The real link still works, so it was the changes that made the others fail.
        using var confirmed = await browser.ConfirmEmailAsync(new Uri(link));
        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(confirmed));
    }

    [SqlServerFact]
    public async Task ChangedResetLinks_KeepThePassword()
    {
        var account = await AddAccountAsync();
        var other = await AddAccountAsync();
        using var browser = new SignInBrowser(database.Application);
        var link = await RequestResetAsync(browser, account.Email);
        var form = await browser.GetHtmlAsync(new Uri(link).PathAndQuery);
        var token = link[(link.IndexOf("&token=", StringComparison.Ordinal) + 7)..];

        foreach (var changed in new[]
            { form.Replace(account.Id, other.Id), form.Replace(account.Id, "unknown"), form.Replace(token, token[..^8]) })
        {
            Assert.NotEqual(form, changed);
            using var response = await browser.SendResetFormAsync(changed, NewPassword);
            Assert.Contains(LinkFailed, await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(account.PasswordHash, (await FindAsync(account.Id)).PasswordHash);
        Assert.Equal(other.PasswordHash, (await FindAsync(other.Id)).PasswordHash);

        // The real form still works, so it was the changes that made the others fail.
        using var reset = await browser.SendResetFormAsync(form, NewPassword);
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(reset));
    }

    [SqlServerFact]
    public async Task ExpiredLinks_ChangeNothing()
    {
        // Its own copy of the application, because this changes how long links last.
        await using var application = database.Application.WithWebHostBuilder(_ => { });
        var unconfirmed = await AddAccountAsync(isConfirmed: false);
        var confirmed = await AddAccountAsync();
        using var browser = new SignInBrowser(application);
        var confirmation = await RequestConfirmationAsync(browser, unconfirmed.Email);
        var form = await browser.GetHtmlAsync(new Uri(await RequestResetAsync(browser, confirmed.Email)).PathAndQuery);

        var links = application.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
        var lifespan = links.TokenLifespan;
        links.TokenLifespan = TimeSpan.FromMinutes(-1);
        using var expiredConfirmation = await browser.ConfirmEmailAsync(new Uri(confirmation));
        using var expiredReset = await browser.SendResetFormAsync(form, NewPassword);

        Assert.Contains(LinkFailed, await expiredConfirmation.Content.ReadAsStringAsync());
        Assert.Contains(LinkFailed, await expiredReset.Content.ReadAsStringAsync());
        Assert.False((await FindAsync(unconfirmed.Id)).EmailConfirmed);
        Assert.Equal(confirmed.PasswordHash, (await FindAsync(confirmed.Id)).PasswordHash);

        // Both work with the usual time, so it was only the time that made them fail.
        links.TokenLifespan = lifespan;
        using var inTimeConfirmation = await browser.ConfirmEmailAsync(new Uri(confirmation));
        using var inTimeReset = await browser.SendResetFormAsync(form, NewPassword);
        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(inTimeConfirmation));
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(inTimeReset));
    }

    private static async Task AssertEveryPageNeedsSignInAsync(SignInBrowser browser)
    {
        foreach (var page in AuthorizationTests.ProtectedPages)
        {
            using var response = await browser.Client.GetAsync(page);
            Assert.Contains("/Account/Login", SignInBrowser.RedirectOf(response));
        }
    }

    private async Task<string> RegisterAndConfirmAsync(SignInBrowser browser, string type)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        using var registered = await browser.RegisterAsync(type, email, Password);
        using var confirmed = await browser.ConfirmEmailAsync(
            RecordingEmailSender.LinkIn(await database.Emails.WaitForAsync(email)));
        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(confirmed));
        return email;
    }

    private async Task<string> RequestConfirmationAsync(SignInBrowser browser, string email)
    {
        using var response = await browser.ResendConfirmationAsync(email);
        return RecordingEmailSender.LinkIn(await database.Emails.WaitForAsync(email)).ToString();
    }

    private async Task<string> RequestResetAsync(SignInBrowser browser, string email)
    {
        using var response = await browser.ForgotPasswordAsync(email);
        return RecordingEmailSender.LinkIn(await database.Emails.WaitForAsync(email)).ToString();
    }

    /// <summary>Saves an account without the registration page, which cannot create an admin.</summary>
    private async Task<SavedAccount> AddAccountAsync(bool isConfirmed = true, string? role = null)
    {
        var userId = await database.AddUserAsync();
        return await database.RunAsync(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(userId))!;
            user.EmailConfirmed = isConfirmed;
            Assert.True((await users.AddPasswordAsync(user, Password)).Succeeded);
            if (role is not null)
            {
                Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            }

            return new SavedAccount(user.Id, user.Email!, user.PasswordHash!);
        });
    }

    private Task<ApplicationUser> FindAsync(string userId) => database.RunAsync(services =>
        services.GetRequiredService<ApplicationDbContext>().Users.SingleAsync(user => user.Id == userId));

    private sealed record SavedAccount(string Id, string Email, string PasswordHash);
}

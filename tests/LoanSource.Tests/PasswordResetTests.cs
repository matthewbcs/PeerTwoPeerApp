using System.Buffers.Text;
using System.Net;
using System.Text;
using LoanSource.Application.Email;
using LoanSource.Infrastructure.Identity;
using LoanSource.Tests.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LoanSource.Tests;

/// <summary>
/// Resets forgotten passwords through the real pages. The accounts and emails are kept in memory, so none of these
/// tests need a SQL Server or send anything. RegistrationIntegrationTests covers the same with a real database.
/// </summary>
public sealed class PasswordResetTests : IDisposable
{
    private const string Email = "someone@example.com";
    private const string Other = "other@example.com";
    private const string OldPassword = "Test-only-1";
    private const string NewPassword = "New-pass-2";
    private const string LinkFailed = "This link does not work";

    private readonly RecordingEmailSender _emails = new();
    private readonly RecordingLoggerProvider _logs = new();
    private WebApplicationFactory<Program> _factory;

    public PasswordResetTests() =>
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=PasswordReset");
            builder.UseSetting("Database:UpdateOnStartup", "false");
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IUserStore<ApplicationUser>>(new InMemoryUserStore());
                services.AddSingleton<IEmailSender>(_emails);
            });
        });

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Link_ReplacesThePasswordOfOnlyItsOwnAccount()
    {
        await AddUserAsync(Email);
        await AddUserAsync(Other);
        using var browser = new SignInBrowser(_factory);
        Assert.Contains("href=\"/Account/ForgotPassword\"", await browser.GetHtmlAsync("/Account/Login"));
        var link = await RequestLinkAsync(browser, Email);

        using var response = await browser.ResetPasswordAsync(link, NewPassword);

        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(response));
        Assert.Contains("You can now sign in", await browser.GetHtmlAsync("/Account/PasswordChanged"));
        Assert.False(await CanSignInAsync(Email, OldPassword));
        Assert.True(await CanSignInAsync(Email, NewPassword));
        Assert.True(await CanSignInAsync(Other, OldPassword));
    }

    /// <summary>Some email programs open every link to check it. That must not use the link up.</summary>
    [Fact]
    public async Task OpeningTheLink_ChangesNothing()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var opened = await browser.Client.GetAsync(link.PathAndQuery);

        opened.EnsureSuccessStatusCode();
        Assert.True(opened.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(opened.Headers.GetValues("Referrer-Policy")));
        Assert.True(await CanSignInAsync(Email, OldPassword));
        using var response = await browser.ResetPasswordAsync(link, NewPassword);
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(response));
    }

    [Fact]
    public async Task UsedLink_IsRefused()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        var form = await browser.GetHtmlAsync(link.PathAndQuery);
        using var first = await browser.SendResetFormAsync(form, NewPassword);

        using var second = await browser.SendResetFormAsync(form, "Third-pass-3");

        Assert.Contains(LinkFailed, await second.Content.ReadAsStringAsync());
        Assert.Contains(LinkFailed, await browser.GetHtmlAsync(link.PathAndQuery));
        Assert.True(await CanSignInAsync(Email, NewPassword));
    }

    [Fact]
    public async Task ExpiredLink_IsRefused()
    {
        var lifespan = TimeSpan.FromHours(1);
        _factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = lifespan)));
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        var form = await browser.GetHtmlAsync(link.PathAndQuery);

        // The link expires while the form is open.
        _factory.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>()
            .Value.TokenLifespan = TimeSpan.FromMinutes(-1);
        using var response = await browser.SendResetFormAsync(form, NewPassword);

        Assert.Contains(LinkFailed, await response.Content.ReadAsStringAsync());
        Assert.Contains(LinkFailed, await browser.GetHtmlAsync(link.PathAndQuery));
        Assert.True(await CanSignInAsync(Email, OldPassword));
    }

    [Fact]
    public async Task ChangedLinks_GetTheSameAnswer()
    {
        var id = await AddUserAsync(Email);
        var otherId = await AddUserAsync(Other);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        var form = await browser.GetHtmlAsync(link.PathAndQuery);
        var token = TokenOf(link);
        string confirmationToken;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            confirmationToken = EncodeToken(
                await users.GenerateEmailConfirmationTokenAsync((await users.FindByIdAsync(id))!));
        }

        var unknownAccount = await TryAsync("unknown", token);

        Assert.Contains(LinkFailed, unknownAccount);
        Assert.Equal(unknownAccount, await TryAsync(otherId, token));
        Assert.Equal(unknownAccount, await TryAsync(id, token[..^8]));
        Assert.Equal(unknownAccount, await TryAsync(id, "not*a*token"));
        Assert.Equal(unknownAccount, await TryAsync(id, confirmationToken));
        Assert.Equal(unknownAccount, await TryAsync(id, ""));
        Assert.Equal(unknownAccount, await browser.GetHtmlAsync("/Account/ResetPassword"));
        Assert.True(await CanSignInAsync(Email, OldPassword));
        Assert.True(await CanSignInAsync(Other, OldPassword));

        // Opens the link, and also sends the form, as someone could without opening it.
        async Task<string> TryAsync(string userId, string value)
        {
            var opened = await browser.GetHtmlAsync(
                $"/Account/ResetPassword?userId={userId}&token={Uri.EscapeDataString(value)}");
            using var response = await browser.SendResetFormAsync(
                form.Replace(id, userId).Replace(token, value), NewPassword);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(opened, await response.Content.ReadAsStringAsync());
            return opened;
        }
    }

    [Theory]
    [InlineData("", "", "Enter a new password.", "Enter the new password again.")]
    [InlineData(NewPassword, "Different-3", "The passwords do not match.")]
    [InlineData("weak", "weak", "Passwords must be at least 6 characters.", "Passwords must have at least one digit")]
    public async Task InvalidPassword_SaysWhatToFixAndKeepsTheLink(string password, string confirm, params string[] messages)
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var refused = await browser.ResetPasswordAsync(link, password, confirm);
        var html = await refused.Content.ReadAsStringAsync();

        Assert.All(messages, message => Assert.Contains(message, html));
        Assert.True(await CanSignInAsync(Email, OldPassword));
        using var response = await browser.SendResetFormAsync(html, NewPassword);
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(response));
    }

    /// <summary>People often ask for a new password after too many wrong ones.</summary>
    [Fact]
    public async Task Reset_EndsALockoutFromWrongPasswords()
    {
        await AddUserAsync(Email);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.False(await CanSignInAsync(Email, "Wrong-1"));
        }

        Assert.False(await CanSignInAsync(Email, OldPassword));

        await ResetAsync();

        Assert.True(await CanSignInAsync(Email, NewPassword));
    }

    [Fact]
    public async Task Reset_KeepsALongerLockout()
    {
        await AddUserAsync(Email, user => user.LockoutEnd = DateTimeOffset.UtcNow.AddDays(1));

        await ResetAsync();

        Assert.False(await CanSignInAsync(Email, NewPassword));
    }

    [Fact]
    public async Task FormWithoutAToken_ChangesNothing()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var response = await browser.Client.PostAsync(
            $"{link.PathAndQuery}&Password={NewPassword}&ConfirmPassword={NewPassword}", null);

        Assert.Equal("/Account/ResetPassword", SignInBrowser.RedirectOf(response));
        Assert.True(await CanSignInAsync(Email, OldPassword));
    }

    [Fact]
    public async Task Request_OnlyEmailsConfirmedAccountsAndNeverTells()
    {
        const string unconfirmed = "unconfirmed@example.com";
        await AddUserAsync(Email);
        await AddUserAsync(unconfirmed, user => user.EmailConfirmed = false);
        await AddUserAsync(Other);
        using var browser = new SignInBrowser(_factory);

        // The second request for the same account comes too soon to send another email.
        foreach (var email in new[] { "nobody@example.com", unconfirmed, Email, Email.ToUpperInvariant(), Other })
        {
            using var response = await browser.ForgotPasswordAsync(email);
            Assert.Equal("/Account/PasswordResetSent", SignInBrowser.RedirectOf(response));
            Assert.Empty(await response.Content.ReadAsStringAsync());
        }

        // Requests are handled in order, so the others are done by the time this one arrives.
        await _emails.WaitForAsync(Other);
        Assert.Equal([Email, Other], _emails.Sent.Select(message => message.To));
        Assert.Contains("If there is a confirmed account", await browser.GetHtmlAsync("/Account/PasswordResetSent"));
    }

    [Theory]
    [InlineData("", "Enter your email address.")]
    [InlineData("someone", "Enter an email address, such as name@example.com.")]
    public async Task InvalidRequest_SaysWhatToFix(string email, string message)
    {
        using var browser = new SignInBrowser(_factory);

        using var response = await browser.ForgotPasswordAsync(email);

        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TokensAddressesAndPasswords_AreNotLogged()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        var form = await browser.GetHtmlAsync(link.PathAndQuery);

        using var reset = await browser.SendResetFormAsync(form, NewPassword);
        using var refused = await browser.SendResetFormAsync(form, NewPassword);

        Assert.Contains(_logs.Entries, entry => entry.Message.StartsWith("Reset the password of account"));
        Assert.All(new[] { TokenOf(link), Email, NewPassword }, secret =>
            Assert.DoesNotContain(_logs.Entries, entry => entry.ToString().Contains(secret)));
    }

    /// <summary>The Host header comes from the visitor, so a link must not use it on a live site.</summary>
    [Fact]
    public async Task Link_StartsWithThePublicUrl()
    {
        UseProduction("https://www.example.com");
        await AddUserAsync(Email);

        await RequestFromAnotherHostAsync();

        var message = await _emails.WaitForAsync(Email);
        Assert.StartsWith("https://www.example.com/Account/ResetPassword?userId=", RecordingEmailSender.LinkIn(message).ToString());
        Assert.DoesNotContain("evil.example", message.TextBody + message.HtmlBody);
    }

    [Fact]
    public async Task MissingPublicUrl_SendsNothingOnALiveSite()
    {
        UseProduction("");
        await AddUserAsync(Email);

        await RequestFromAnotherHostAsync();

        Assert.Contains(_logs.Entries, entry =>
            entry.Level == LogLevel.Error && entry.Message.Contains("Application:PublicUrl is missing"));
        Assert.Empty(_emails.Sent);
    }

    private void UseProduction(string publicUrl) => _factory = _factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Application:PublicUrl", publicUrl);
    });

    private async Task RequestFromAnotherHostAsync()
    {
        using var browser = new SignInBrowser(_factory);
        browser.Client.DefaultRequestHeaders.Host = "evil.example";
        using var response = await browser.ForgotPasswordAsync(Email);
        Assert.Equal("/Account/PasswordResetSent", SignInBrowser.RedirectOf(response));
    }

    private async Task ResetAsync()
    {
        using var browser = new SignInBrowser(_factory);
        using var response = await browser.ResetPasswordAsync(await RequestLinkAsync(browser, Email), NewPassword);
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(response));
    }

    private async Task<Uri> RequestLinkAsync(SignInBrowser browser, string email)
    {
        using var response = await browser.ForgotPasswordAsync(email);
        return RecordingEmailSender.LinkIn(await _emails.WaitForAsync(email));
    }

    private static string TokenOf(Uri link) =>
        link.Query[(link.Query.IndexOf("&token=", StringComparison.Ordinal) + 7)..];

    /// <summary>Writes a token as the links do.</summary>
    private static string EncodeToken(string token) =>
        Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));

    private async Task<bool> CanSignInAsync(string email, string password)
    {
        using var browser = new SignInBrowser(_factory);
        using var response = await browser.SignInAsync(email, password);
        return response.StatusCode == HttpStatusCode.Redirect;
    }

    private async Task<string> AddUserAsync(string email, Action<ApplicationUser>? change = null)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        change?.Invoke(user);
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .CreateAsync(user, OldPassword)).Succeeded);
        return user.Id;
    }
}

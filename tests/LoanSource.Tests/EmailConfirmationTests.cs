using System.Net;
using LoanSource.Application.Email;
using LoanSource.Infrastructure.Identity;
using LoanSource.Tests.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LoanSource.Tests;

/// <summary>
/// Confirms email addresses through the real pages. The accounts and emails are kept in memory, so none of these
/// tests need a SQL Server or send anything. RegistrationIntegrationTests covers the same with a real database.
/// </summary>
public sealed class EmailConfirmationTests : IDisposable
{
    private const string Email = "new@example.com";
    private const string Password = "Test-only-1";
    private const string LinkFailed = "This link does not work";

    private readonly RecordingEmailSender _emails = new();
    private readonly RecordingLoggerProvider _logs = new();
    private WebApplicationFactory<Program> _factory;

    public EmailConfirmationTests() =>
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=db.invalid;Database=Confirmation");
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
    public async Task Link_ConfirmsOnlyItsOwnAccount()
    {
        const string other = "other@example.com";
        await AddUserAsync(Email);
        await AddUserAsync(other);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var refused = await browser.SignInAsync(Email, Password);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.False(refused.Headers.Contains("Set-Cookie"));

        using var response = await browser.ConfirmEmailAsync(link);

        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(response));
        Assert.Contains("You can now sign in", await browser.GetHtmlAsync("/Account/EmailConfirmed"));
        Assert.True(await IsConfirmedAsync(Email));
        Assert.False(await IsConfirmedAsync(other));
        using var signedIn = await browser.SignInAsync(Email, Password);
        Assert.Equal("/", SignInBrowser.RedirectOf(signedIn));
    }

    /// <summary>Some email programs open every link to check it. That must not use the link up.</summary>
    [Fact]
    public async Task OpeningTheLink_ChangesNothing()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var response = await browser.Client.GetAsync(link.PathAndQuery);

        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.False(await IsConfirmedAsync(Email));
    }

    [Fact]
    public async Task UsedLink_IsRefused()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        using var first = await browser.ConfirmEmailAsync(link);

        using var second = await browser.ConfirmEmailAsync(link);

        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(first));
        Assert.Contains(LinkFailed, await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExpiredLink_IsRefused()
    {
        _factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromMinutes(-1))));
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var response = await browser.ConfirmEmailAsync(link);

        Assert.Contains(LinkFailed, await response.Content.ReadAsStringAsync());
        Assert.False(await IsConfirmedAsync(Email));
    }

    [Fact]
    public async Task ChangedLinks_GetTheSameAnswer()
    {
        const string other = "other@example.com";
        await AddUserAsync(Email);
        var otherId = await AddUserAsync(other);
        using var browser = new SignInBrowser(_factory);
        var link = (await RequestLinkAsync(browser, Email)).PathAndQuery;
        var start = link[..link.IndexOf("?", StringComparison.Ordinal)];
        var token = link[(link.IndexOf("&token=", StringComparison.Ordinal) + 7)..];
        var id = link[(link.IndexOf("userId=", StringComparison.Ordinal) + 7)..link.IndexOf('&')];

        var unknownAccount = await ConfirmAsync($"{start}?userId=unknown&token={token}");

        Assert.Contains(LinkFailed, unknownAccount);
        Assert.Equal(unknownAccount, await ConfirmAsync($"{start}?userId={otherId}&token={token}"));
        Assert.Equal(unknownAccount, await ConfirmAsync($"{start}?userId={id}&token={token[..^8]}"));
        Assert.Equal(unknownAccount, await ConfirmAsync($"{start}?userId={id}&token=not*a*token"));
        Assert.Equal(unknownAccount, await browser.GetHtmlAsync($"{start}?userId={id}"));
        Assert.Equal(unknownAccount, await browser.GetHtmlAsync(start));
        Assert.False(await IsConfirmedAsync(Email));
        Assert.False(await IsConfirmedAsync(other));

        async Task<string> ConfirmAsync(string url)
        {
            using var response = await browser.ConfirmEmailAsync(new Uri("http://localhost" + url));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }
    }

    [Fact]
    public async Task FormWithoutAToken_ConfirmsNothing()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);

        using var response = await browser.Client.PostAsync(link.PathAndQuery, null);

        Assert.Equal("/Account/ConfirmEmail", SignInBrowser.RedirectOf(response));
        Assert.False(await IsConfirmedAsync(Email));
    }

    [Fact]
    public async Task Resend_OnlyEmailsUnconfirmedAccountsAndNeverTells()
    {
        const string confirmed = "confirmed@example.com";
        const string last = "last@example.com";
        await AddUserAsync(Email);
        await AddUserAsync(confirmed, isConfirmed: true);
        await AddUserAsync(last);
        using var browser = new SignInBrowser(_factory);

        // The second request for the same account comes too soon to send another email.
        foreach (var email in new[] { "nobody@example.com", confirmed, Email, Email.ToUpperInvariant(), last })
        {
            using var response = await browser.ResendConfirmationAsync(email);
            Assert.Equal("/Account/ConfirmationSent", SignInBrowser.RedirectOf(response));
        }

        // Requests are handled in order, so the others are done by the time this one arrives.
        await _emails.WaitForAsync(last);
        Assert.Equal([Email, last], _emails.Sent.Select(message => message.To));
    }

    [Theory]
    [InlineData("", "Enter your email address.")]
    [InlineData("someone", "Enter an email address, such as name@example.com.")]
    public async Task InvalidResendForm_SaysWhatToFix(string email, string message)
    {
        using var browser = new SignInBrowser(_factory);

        using var response = await browser.ResendConfirmationAsync(email);

        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FailedEmail_IsLoggedAndCanBeAskedForAgain()
    {
        var failing = new FailOnce(_emails);
        _factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(failing)));
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);

        using var first = await browser.ResendConfirmationAsync(Email);
        using var second = await browser.ResendConfirmationAsync(Email);

        Assert.Equal("/Account/ConfirmationSent", SignInBrowser.RedirectOf(first));
        await _emails.WaitForAsync(Email);
        Assert.Single(_logs.Entries, entry => entry is { Level: LogLevel.Error, Exception: EmailDeliveryException });
    }

    [Fact]
    public async Task TokensAndAddresses_AreNotLogged()
    {
        await AddUserAsync(Email);
        using var browser = new SignInBrowser(_factory);
        var link = await RequestLinkAsync(browser, Email);
        var token = link.Query[(link.Query.IndexOf("&token=", StringComparison.Ordinal) + 7)..];

        using var confirmed = await browser.ConfirmEmailAsync(link);
        using var refused = await browser.ConfirmEmailAsync(link);

        Assert.Contains(_logs.Entries, entry => entry.Message.StartsWith("Confirmed the email address"));
        Assert.DoesNotContain(_logs.Entries, entry => entry.ToString().Contains(token));
        Assert.DoesNotContain(_logs.Entries, entry => entry.ToString().Contains(Email));
    }

    /// <summary>The Host header comes from the visitor, so a link must not use it on a live site.</summary>
    [Theory]
    [InlineData("https://www.example.com")]
    [InlineData("https://www.example.com/")]
    public async Task Link_StartsWithThePublicUrl(string publicUrl)
    {
        UseProduction(publicUrl);
        await AddUserAsync(Email);

        await ResendFromAnotherHostAsync();

        var message = await _emails.WaitForAsync(Email);
        Assert.StartsWith("https://www.example.com/Account/ConfirmEmail?userId=", RecordingEmailSender.LinkIn(message).ToString());
        Assert.DoesNotContain("evil.example", message.TextBody + message.HtmlBody);
    }

    [Fact]
    public async Task MissingPublicUrl_SendsNothingOnALiveSite()
    {
        UseProduction("");
        await AddUserAsync(Email);

        await ResendFromAnotherHostAsync();

        Assert.Contains(_logs.Entries, entry =>
            entry.Level == LogLevel.Error && entry.Message.Contains("Application:PublicUrl is missing"));
        Assert.Empty(_emails.Sent);
    }

    private void UseProduction(string publicUrl) => _factory = _factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("Application:PublicUrl", publicUrl);
    });

    private async Task ResendFromAnotherHostAsync()
    {
        using var browser = new SignInBrowser(_factory);
        browser.Client.DefaultRequestHeaders.Host = "evil.example";
        using var response = await browser.ResendConfirmationAsync(Email);
        Assert.Equal("/Account/ConfirmationSent", SignInBrowser.RedirectOf(response));
    }

    private async Task<Uri> RequestLinkAsync(SignInBrowser browser, string email)
    {
        using var response = await browser.ResendConfirmationAsync(email);
        return RecordingEmailSender.LinkIn(await _emails.WaitForAsync(email));
    }

    private async Task<string> AddUserAsync(string email, bool isConfirmed = false)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = isConfirmed };
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .CreateAsync(user, Password)).Succeeded);
        return user.Id;
    }

    private async Task<bool> IsConfirmedAsync(string email)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
        return user!.EmailConfirmed;
    }

    private sealed class FailOnce(IEmailSender next) : IEmailSender
    {
        private bool _failed;

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (_failed)
            {
                return next.SendAsync(message, cancellationToken);
            }

            _failed = true;
            throw new EmailDeliveryException("The email could not be sent.");
        }
    }
}

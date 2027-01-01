using LoanSource.Application.Accounts;
using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using LoanSource.Tests.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>Registers accounts in a real SQL Server database.</summary>
[Collection(DatabaseCollection.Name)]
public class RegistrationIntegrationTests(TestDatabase database)
{
    private const string Password = "Test-only-1";

    [SqlServerFact]
    public Task Borrower_GetsOneRoleAndOneProfile() => CheckAccountAsync("Borrower", borrowers: 1, investors: 0);

    [SqlServerFact]
    public Task Investor_GetsOneRoleAndOneProfile() => CheckAccountAsync("Investor", borrowers: 0, investors: 1);

    [SqlServerFact]
    public async Task Admin_CannotBeRegistered()
    {
        var email = NewEmail();
        using var browser = new SignInBrowser(database.Application);

        using var asType = await browser.RegisterAsync("Admin", email, Password);
        Assert.Null(await FindAsync(email));

        // Extra fields are ignored.
        using var asExtra = await browser.RegisterAsync("Borrower", email, Password,
            extra: [new("Role", "Admin"), new("Roles", "Admin"), new("EmailConfirmed", "true")]);
        var account = await FindAsync(email);
        Assert.Equal(["Borrower"], account!.Roles);
        Assert.False(account.User.EmailConfirmed);
    }

    [SqlServerFact]
    public async Task NewAccount_CanSignInOnceTheEmailIsConfirmed()
    {
        var email = NewEmail();
        using var browser = new SignInBrowser(database.Application);
        using var registered = await browser.RegisterAsync("Borrower", email, Password);

        using var refused = await browser.SignInAsync(email, Password);
        await browser.AssertSignedOutAsync();

        var link = RecordingEmailSender.LinkIn(await database.Emails.WaitForAsync(email));
        using var confirmed = await browser.ConfirmEmailAsync(link);
        Assert.Equal("/Account/EmailConfirmed", SignInBrowser.RedirectOf(confirmed));
        Assert.True((await FindAsync(email))!.User.EmailConfirmed);

        using var again = await browser.ConfirmEmailAsync(link);
        Assert.Contains("This link does not work", await again.Content.ReadAsStringAsync());

        using var signedIn = await browser.SignInAsync(email, Password);
        Assert.Contains(email, await browser.GetHtmlAsync("/"));

        // The role saved at registration decides which pages open.
        Assert.Contains(email, await browser.GetHtmlAsync("/Borrowers"));
        using var investors = await browser.Client.GetAsync("/Investors");
        Assert.Contains("/Account/AccessDenied", SignInBrowser.RedirectOf(investors));
    }

    [SqlServerFact]
    public async Task ForgottenPassword_IsReplacedThroughTheLink()
    {
        const string newPassword = "New-pass-2";
        var userId = await database.AddUserAsync();
        var email = await database.RunAsync(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(userId))!;
            user.EmailConfirmed = true;
            Assert.True((await users.AddPasswordAsync(user, Password)).Succeeded);
            return user.Email!;
        });
        using var browser = new SignInBrowser(database.Application);

        using var requested = await browser.ForgotPasswordAsync(email);
        var link = RecordingEmailSender.LinkIn(await database.Emails.WaitForAsync(email));
        var form = await browser.GetHtmlAsync(link.PathAndQuery);
        using var reset = await browser.SendResetFormAsync(form, newPassword);
        Assert.Equal("/Account/PasswordChanged", SignInBrowser.RedirectOf(reset));

        using var again = await browser.SendResetFormAsync(form, "Third-pass-3");
        Assert.Contains("This link does not work", await again.Content.ReadAsStringAsync());

        using var oldPassword = await browser.SignInAsync(email, Password);
        await browser.AssertSignedOutAsync();
        using var signedIn = await browser.SignInAsync(email, newPassword);
        Assert.Contains(email, await browser.GetHtmlAsync("/"));
    }

    [SqlServerFact]
    public async Task EmailInUse_LeavesTheAccountAsItWas()
    {
        var email = NewEmail();
        Assert.Equal(RegistrationStatus.Created, (await RegisterAsync(AccountType.Borrower, email)).Status);
        var before = await FindAsync(email);

        var again = await RegisterAsync(AccountType.Investor, email.ToUpperInvariant(), "Other-pass-2");

        Assert.Equal(RegistrationStatus.EmailInUse, again.Status);
        var after = await FindAsync(email);
        Assert.Equal(before!.User.PasswordHash, after!.User.PasswordHash);
        Assert.Equal(["Borrower"], after.Roles);
        Assert.Equal((1, 0), (after.Borrowers, after.Investors));
    }

    [SqlServerFact]
    public async Task SimultaneousRequests_CreateOneAccount()
    {
        var email = NewEmail();

        var results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => RegisterAsync(AccountType.Investor, email)));

        Assert.Single(results, result => result.Status == RegistrationStatus.Created);
        Assert.Equal(7, results.Count(result => result.Status == RegistrationStatus.EmailInUse));
        Assert.Equal(1, (await FindAsync(email))!.Investors);
    }

    [SqlServerFact]
    public async Task WeakPassword_IsRejectedWithReasons()
    {
        var email = NewEmail();

        var result = await RegisterAsync(AccountType.Borrower, email, "weak");

        Assert.Equal(RegistrationStatus.PasswordRejected, result.Status);
        Assert.NotEmpty(result.PasswordErrors);
        Assert.Null(await FindAsync(email));
    }

    /// <summary>The user and role are saved by then, so this fails if they are not undone.</summary>
    [SqlServerFact]
    public async Task FailedProfile_LeavesNothingBehind()
    {
        var email = NewEmail();
        var failure = new FailProfiles();
        await using var application = database.Application.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(failure))));

        await Assert.ThrowsAsync<InvalidOperationException>(() => RegisterAsync(application, AccountType.Borrower, email, Password));

        Assert.True(failure.UserWasSaved);
        Assert.Null(await FindAsync(email));
        Assert.Equal(RegistrationStatus.Created, (await RegisterAsync(AccountType.Borrower, email)).Status);
    }

    private async Task CheckAccountAsync(string type, int borrowers, int investors)
    {
        // The apostrophe is a character that Identity refuses in a user name by default.
        var email = "o'" + NewEmail();
        using var browser = new SignInBrowser(database.Application);

        using var response = await browser.RegisterAsync(type, email, Password, null, " Zoë ", "O'Brien-Łukasz ");

        Assert.Equal("/Account/Registered", SignInBrowser.RedirectOf(response));
        var account = await FindAsync(email);
        Assert.NotNull(account);
        Assert.Equal([type], account.Roles);
        Assert.Equal((borrowers, investors), (account.Borrowers, account.Investors));
        Assert.Equal(("Zoë", "O'Brien-Łukasz"), account.Name);
        Assert.False(account.User.EmailConfirmed);
        Assert.NotNull(account.User.PasswordHash);
        Assert.DoesNotContain(Password, account.User.PasswordHash);
    }

    [SqlServerFact]
    public async Task BlankName_IsRefusedBeforeAnythingIsSaved()
    {
        var email = NewEmail();

        await Assert.ThrowsAsync<ArgumentException>(() => database.RunAsync(services =>
            services.GetRequiredService<IAccountRegistration>()
                .RegisterAsync(AccountType.Borrower, email, Password, "Ann", " ")));

        Assert.Null(await FindAsync(email));
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private Task<RegistrationResult> RegisterAsync(AccountType type, string email, string password = Password) =>
        RegisterAsync(database.Application, type, email, password);

    private static async Task<RegistrationResult> RegisterAsync(
        WebApplicationFactory<Program> application, AccountType type, string email, string password)
    {
        await using var scope = application.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAccountRegistration>()
            .RegisterAsync(type, email, password, "Ann", "Smith");
    }

    private Task<Account?> FindAsync(string email) => database.RunAsync(async services =>
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not { } user)
        {
            return null;
        }

        var context = services.GetRequiredService<ApplicationDbContext>();
        var borrowers = await context.BorrowerProfiles.Where(profile => profile.UserId == user.Id).ToListAsync();
        var investors = await context.InvestorProfiles.Where(profile => profile.UserId == user.Id).ToListAsync();
        var name = borrowers.Select(profile => (profile.FirstName, profile.LastName))
            .Concat(investors.Select(profile => (profile.FirstName, profile.LastName)))
            .Single();
        return new Account(user, await users.GetRolesAsync(user), borrowers.Count, investors.Count, name);
    });

    private sealed record Account(ApplicationUser User, IList<string> Roles, int Borrowers, int Investors, (string? First, string? Last) Name);

    private sealed class FailProfiles : SaveChangesInterceptor
    {
        public bool UserWasSaved { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var entries = eventData.Context!.ChangeTracker.Entries().ToList();
            if (entries.Any(entry => entry.Entity is BorrowerProfile))
            {
                UserWasSaved = entries.Any(entry => entry is { Entity: ApplicationUser, State: EntityState.Unchanged });
                throw new InvalidOperationException("The profile could not be saved.");
            }

            return ValueTask.FromResult(result);
        }
    }
}

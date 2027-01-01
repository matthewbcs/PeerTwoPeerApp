using LoanSource.Application.Accounts;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>Checks user accounts and roles in a real SQL Server database.</summary>
[Collection(DatabaseCollection.Name)]
public class IdentityIntegrationTests(TestDatabase database)
{
    [SqlServerFact]
    public async Task User_IsSavedAndFoundByEmail()
    {
        const string password = "Test-only-1";
        var email = $"{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser { UserName = email, Email = email };

        var created = await WithUsersAsync(users => users.CreateAsync(user, password));
        Assert.True(created.Succeeded, created.ToString());

        var (found, rightPassword, wrongPassword) = await WithUsersAsync(async users =>
        {
            var saved = await users.FindByEmailAsync(email.ToUpperInvariant());
            Assert.NotNull(saved);
            return (saved, await users.CheckPasswordAsync(saved, password), await users.CheckPasswordAsync(saved, "Wrong-1"));
        });

        Assert.Equal(user.Id, found.Id);
        Assert.Equal(email, found.Email);
        Assert.DoesNotContain(password, found.PasswordHash);
        Assert.True(rightPassword);
        Assert.False(wrongPassword);
    }

    [SqlServerFact]
    public async Task SecondUser_CannotUseTheSameEmail()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await WithUsersAsync(users => users.CreateAsync(new ApplicationUser { UserName = "first-" + email, Email = email }));

        var result = await WithUsersAsync(users =>
            users.CreateAsync(new ApplicationUser { UserName = "second-" + email, Email = email }));

        Assert.Equal("DuplicateEmail", Assert.Single(result.Errors).Code);
    }

    [SqlServerFact]
    public async Task Startup_CreatesTheRolesAndNoUsers()
    {
        Assert.Equal(["Admin", "Borrower", "Investor"], (await ReadRolesAsync()).Select(role => role.Name));
        Assert.Equal(0, database.UsersAfterStartup);
    }

    [SqlServerFact]
    public async Task SeedingAgain_OnlyAddsWhatIsMissing()
    {
        var before = await ReadRolesAsync();

        await SeedAsync();
        Assert.Equal(before.Select(role => role.Id), (await ReadRolesAsync()).Select(role => role.Id));

        await database.RunAsync(async services =>
        {
            var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
            return await roles.DeleteAsync((await roles.FindByNameAsync(RoleNames.Investor))!);
        });
        Assert.Equal(["Admin", "Borrower"], (await ReadRolesAsync()).Select(role => role.Name));

        await SeedAsync();
        var after = await ReadRolesAsync();
        Assert.Equal(["Admin", "Borrower", "Investor"], after.Select(role => role.Name));
        Assert.Equal(before.Take(2).Select(role => role.Id), after.Take(2).Select(role => role.Id));
    }

    [SqlServerFact]
    public async Task User_CanSignInAndOut()
    {
        const string password = "Test-only-1";
        var email = $"{Guid.NewGuid():N}@example.com";
        await WithUsersAsync(users => users.CreateAsync(
            new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true }, password));
        using var browser = new SignInBrowser(database.Application);

        using var refused = await browser.SignInAsync(email, "Wrong-1");
        Assert.DoesNotContain(email, await browser.GetHtmlAsync("/"));
        Assert.Equal(1, (await WithUsersAsync(users => users.FindByEmailAsync(email)))!.AccessFailedCount);

        using var signedIn = await browser.SignInAsync(email, password);
        Assert.Contains(email, await browser.GetHtmlAsync("/"));
        Assert.Equal(0, (await WithUsersAsync(users => users.FindByEmailAsync(email)))!.AccessFailedCount);

        using var signedOut = await browser.SignOutAsync();
        Assert.DoesNotContain(email, await browser.GetHtmlAsync("/"));
    }

    private Task<T> WithUsersAsync<T>(Func<UserManager<ApplicationUser>, Task<T>> action) =>
        database.RunAsync(services => action(services.GetRequiredService<UserManager<ApplicationUser>>()));

    private Task<List<IdentityRole>> ReadRolesAsync() => database.RunAsync(services =>
        services.GetRequiredService<ApplicationDbContext>().Roles.OrderBy(role => role.Name).ToListAsync());

    private Task SeedAsync() => database.RunAsync(async services =>
    {
        await services.GetRequiredService<RoleSeeder>().SeedAsync();
        return true;
    });
}

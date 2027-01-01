using LoanSource.Application.Accounts;
using LoanSource.Application.Customers;
using LoanSource.Domain.Profiles;
using LoanSource.Infrastructure.Identity;
using LoanSource.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Integration;

/// <summary>
/// Checks what the customer search finds in a real SQL Server. Other tests add customers to the same database, so
/// each test puts a tag of its own in the names or email addresses that it searches for.
/// </summary>
[Collection(DatabaseCollection.Name)]
public class CustomerSearchIntegrationTests(TestDatabase database)
{
    private readonly string _tag = "t" + Guid.NewGuid().ToString("N")[..12];

    [SqlServerFact]
    public async Task Customer_IsFoundByEachField()
    {
        var email = await AddAsync(AccountType.Borrower, $"Mary{_tag}", $"O'Neil{_tag}", $"contact-{_tag}@example.com");
        await AddAsync(AccountType.Borrower, $"Mary{_tag}", "Else");

        // Each of these fits only the first customer.
        foreach (var term in new[]
        {
            $"O'Neil{_tag}", $"o'neil{_tag}".ToUpperInvariant(), $"Neil{_tag}",
            $"Mary{_tag} O'Neil{_tag}", $"O'Neil{_tag}   Mary{_tag}", $"mary{_tag} o'n",
            email, email.ToUpperInvariant(), $"contact-{_tag}"
        })
        {
            Assert.Equal((term, email), (term, Assert.Single((await SearchAsync(term)).Customers).Email));
        }

        Assert.Equal(2, (await SearchAsync($"Mary{_tag}")).Total);
        Assert.Equal(0, (await SearchAsync($"Mary{_tag} Nobody{_tag}")).Total);
    }

    [SqlServerTheory]
    [InlineData("+44 7700 900123", "07700 900123")]
    [InlineData("+44 7700 900123", "+447700900123")]
    [InlineData("+44 7700 900123", "0044 7700-900-123")]
    [InlineData("+44 (0)7700 900123", "07700900123")]
    [InlineData("(07700) 900.123", "+44 7700 900123")]
    [InlineData("07700900123", "900 123")]
    [InlineData("020 7946 0018", "020")]
    public async Task Customer_IsFoundByPhoneNumber_HoweverItIsWritten(string saved, string term)
    {
        var email = await AddAsync(AccountType.Investor, phone: saved);
        var other = await AddAsync(AccountType.Investor, phone: "01632 555555");

        var found = await EmailsOfAllPagesAsync(term);

        Assert.Contains(email, found);
        Assert.DoesNotContain(other, found);
    }

    [SqlServerFact]
    public async Task Digits_AlsoFindAnEmailAddress()
    {
        var digits = Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999).ToString();
        var email = await AddAsync(AccountType.Borrower, email: $"{digits}@example.com");

        Assert.Equal(email, Assert.Single((await SearchAsync(digits)).Customers).Email);
    }

    [SqlServerFact]
    public async Task Wildcards_AreOrdinaryCharacters()
    {
        var email = await AddAsync(AccountType.Borrower, $"{_tag}_%[x]");
        await AddAsync(AccountType.Borrower, $"{_tag}abcx");

        Assert.Equal(email, Assert.Single((await SearchAsync($"{_tag}_%[x]")).Customers).Email);
        Assert.Equal(0, (await SearchAsync($"{_tag}%x")).Total);
        Assert.Equal(0, (await SearchAsync($"{_tag}' OR 1=1 --")).Total);
    }

    [SqlServerFact]
    public async Task AccountType_FiltersTheCustomers()
    {
        var borrower = await AddAsync(AccountType.Borrower, _tag);
        var investor = await AddAsync(AccountType.Investor, _tag);

        Assert.Equal(new[] { borrower, investor }.Order(), (await SearchAsync(_tag)).Customers.Select(customer => customer.Email).Order());

        var onlyBorrower = Assert.Single((await SearchAsync(_tag, AccountType.Borrower)).Customers);
        Assert.Equal((borrower, true, false), (onlyBorrower.Email, onlyBorrower.IsBorrower, onlyBorrower.IsInvestor));

        var onlyInvestor = Assert.Single((await SearchAsync(_tag, AccountType.Investor)).Customers);
        Assert.Equal((investor, false, true), (onlyInvestor.Email, onlyInvestor.IsBorrower, onlyInvestor.IsInvestor));
    }

    [SqlServerFact]
    public async Task Admins_AreNeverFound()
    {
        // The first became an admin later and so still has a profile. The second never had one.
        var promoted = await AddAsync(AccountType.Borrower, _tag);
        var admin = await AddAsync(null, _tag);
        await database.RunAsync(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            foreach (var email in new[] { promoted, admin })
            {
                Assert.True((await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, RoleNames.Admin)).Succeeded);
            }

            return true;
        });

        Assert.Equal(0, (await SearchAsync(_tag)).Total);
        Assert.Equal(0, (await SearchAsync(promoted)).Total);
        Assert.Equal(0, (await SearchAsync(admin)).Total);
    }

    [SqlServerFact]
    public async Task CustomerWithTwoProfiles_IsFoundOnce()
    {
        var email = await AddAsync(AccountType.Borrower, _tag);
        await database.RunAsync(async services =>
        {
            var user = await services.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
            var context = services.GetRequiredService<ApplicationDbContext>();
            context.Add(new InvestorProfile { UserId = user!.Id, FirstName = _tag });
            return await context.SaveChangesAsync();
        });

        foreach (var type in new AccountType?[] { null, AccountType.Borrower, AccountType.Investor })
        {
            var found = await SearchAsync(_tag, type);
            Assert.Equal(1, found.Total);
            var customer = Assert.Single(found.Customers);
            Assert.True(customer.IsBorrower && customer.IsInvestor);
        }
    }

    [SqlServerFact]
    public async Task CustomerWithoutAName_IsFoundByEmailAndComesLast()
    {
        var unnamed = await AddAsync(AccountType.Investor, email: $"a-{_tag}@example.com");
        var named = await AddAsync(AccountType.Investor, "Zoe", "Zed", $"z-{_tag}@example.com");

        var found = (await SearchAsync(_tag)).Customers;

        Assert.Equal([named, unnamed], found.Select(customer => customer.Email));
        Assert.Equal((null, null), (found[1].FirstName, found[1].LastName));
    }

    [SqlServerFact]
    public async Task Pages_HoldEveryCustomerOnceInAFixedOrder()
    {
        // Most have the same name, so only the rest of the order keeps them apart.
        var expected = new List<string>();
        for (var number = 0; number < CustomerSearchPage.Size * 2 + 1; number++)
        {
            expected.Add(await AddAsync(
                number % 2 == 0 ? AccountType.Borrower : AccountType.Investor, "Same", _tag, $"{number:00}-{_tag}@example.com"));
        }

        var first = await SearchAsync(_tag);
        var second = await SearchAsync(_tag, page: 2);
        var third = await SearchAsync(_tag, page: 3);

        Assert.Equal((expected.Count, 1, 3), (first.Total, first.Page, first.PageCount));
        Assert.Equal([CustomerSearchPage.Size, CustomerSearchPage.Size, 1],
            new[] { first, second, third }.Select(page => page.Customers.Count));
        Assert.Equal(expected, new[] { first, second, third }.SelectMany(page => page.Customers).Select(customer => customer.Email));

        // Pages that do not exist give the nearest one.
        Assert.Equal(3, (await SearchAsync(_tag, page: int.MaxValue)).Page);
        Assert.Equal(1, (await SearchAsync(_tag, page: int.MinValue)).Page);
    }

    private Task<CustomerSearchPage> SearchAsync(string term, AccountType? type = null, int page = 1) =>
        database.RunAsync(services => services.GetRequiredService<ICustomerSearch>().SearchAsync(term, type, page));

    /// <summary>For terms that can also fit customers of other tests.</summary>
    private async Task<List<string>> EmailsOfAllPagesAsync(string term)
    {
        List<string> emails = [];
        CustomerSearchPage found;
        var page = 1;
        do
        {
            found = await SearchAsync(term, page: page++);
            emails.AddRange(found.Customers.Select(customer => customer.Email));
        }
        while (found.Page < found.PageCount);

        return emails;
    }

    /// <summary>Saves a customer and returns the email address, which is a random one if none is given.</summary>
    /// <param name="type">Null for an account without a profile.</param>
    private Task<string> AddAsync(
        AccountType? type, string? firstName = null, string? lastName = null, string? email = null, string? phone = null) =>
        database.RunAsync(async services =>
        {
            email ??= $"{Guid.NewGuid():N}@example.com";
            var user = new ApplicationUser { UserName = email, Email = email, PhoneNumber = phone };
            var created = await services.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user);
            Assert.True(created.Succeeded, created.ToString());

            if (type is not null)
            {
                var context = services.GetRequiredService<ApplicationDbContext>();
                context.Add(type == AccountType.Borrower
                    ? new BorrowerProfile { UserId = user.Id, FirstName = firstName, LastName = lastName }
                    : (object)new InvestorProfile { UserId = user.Id, FirstName = firstName, LastName = lastName });
                await context.SaveChangesAsync();
            }

            return email;
        });
}

using LoanSource.Application.Accounts;
using LoanSource.Application.Customers;
using LoanSource.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoanSource.Infrastructure.Customers;

/// <summary>
/// Searches in the database, which also does the sorting and paging. Never log the search term, because it is
/// a customer's name, email address or phone number.
/// </summary>
internal sealed class CustomerSearch(ApplicationDbContext context) : ICustomerSearch
{
    public async Task<CustomerSearchPage> SearchAsync(
        string term, AccountType? accountType, int page, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);

        // Starts from the users and joins on the profiles' primary keys, so an account with two profiles is one row.
        var customers =
            from user in context.Users.AsNoTracking()
            join borrower in context.BorrowerProfiles on user.Id equals borrower.UserId into borrowers
            from borrower in borrowers.DefaultIfEmpty()
            join investor in context.InvestorProfiles on user.Id equals investor.UserId into investors
            from investor in investors.DefaultIfEmpty()
            where borrower != null || investor != null
            // An account that became an admin keeps its profile.
            where !(from userRole in context.UserRoles
                    join role in context.Roles on userRole.RoleId equals role.Id
                    where userRole.UserId == user.Id && role.Name == RoleNames.Admin
                    select role).Any()
            select new
            {
                user.Id,
                FirstName = borrower.FirstName ?? investor.FirstName,
                LastName = borrower.LastName ?? investor.LastName,
                user.Email,
                user.PhoneNumber,
                IsBorrower = borrower != null,
                IsInvestor = investor != null
            };

        customers = accountType switch
        {
            null => customers,
            AccountType.Borrower => customers.Where(customer => customer.IsBorrower),
            AccountType.Investor => customers.Where(customer => customer.IsInvestor),
            _ => throw new ArgumentOutOfRangeException(nameof(accountType), accountType, "Unknown account type.")
        };

        // EF Core sends the values as parameters and escapes the wildcards in them, such as % and _.
        if (PhoneSearchTerm.DigitsIn(term) is { } digits)
        {
            var text = term.Trim();
            customers = customers.Where(customer =>
                customer.PhoneNumber!
                    .Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "").Replace(".", "").Replace("+", "")
                    .Contains(digits)
                || customer.Email!.Contains(text));
        }
        else
        {
            // Every word has to match, so a full name works in either order and with any number of spaces.
            foreach (var word in term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                         .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                customers = customers.Where(customer =>
                    customer.FirstName!.Contains(word)
                    || customer.LastName!.Contains(word)
                    || customer.Email!.Contains(word));
            }
        }

        var total = await customers.CountAsync(cancellationToken);
        page = Math.Clamp(page, 1, CustomerSearchPage.PageCountFor(total));

        // The ID makes the order complete, so that nobody is on two pages or on none.
        var found = await customers
            .OrderBy(customer => customer.LastName == null)
            .ThenBy(customer => customer.LastName)
            .ThenBy(customer => customer.FirstName)
            .ThenBy(customer => customer.Email)
            .ThenBy(customer => customer.Id)
            .Skip((page - 1) * CustomerSearchPage.Size)
            .Take(CustomerSearchPage.Size)
            .Select(customer => new CustomerSummary(
                customer.FirstName, customer.LastName, customer.Email ?? "", customer.IsBorrower, customer.IsInvestor))
            .ToListAsync(cancellationToken);

        return new CustomerSearchPage(found, total, page);
    }
}

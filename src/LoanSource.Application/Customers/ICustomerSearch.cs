using LoanSource.Application.Accounts;

namespace LoanSource.Application.Customers;

/// <summary>Finds borrowers and investors for customer service. Only use it behind the CustomerManagement rule.</summary>
public interface ICustomerSearch
{
    /// <summary>
    /// Finds customers by first, last or full name, email address or phone number. A part of one is enough, and the
    /// words can be in any order. Admins are never found, and each customer is found once.
    /// </summary>
    /// <param name="term">What to search for. It cannot be empty.</param>
    /// <param name="accountType">Null for borrowers and investors.</param>
    /// <param name="page">The first page is 1. A page that does not exist gives the nearest one that does.</param>
    Task<CustomerSearchPage> SearchAsync(
        string term, AccountType? accountType, int page, CancellationToken cancellationToken = default);
}

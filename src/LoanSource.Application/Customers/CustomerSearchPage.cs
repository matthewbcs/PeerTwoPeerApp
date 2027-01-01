namespace LoanSource.Application.Customers;

/// <summary>One page of customers that match a search.</summary>
/// <param name="Customers">The customers on this page, by last name. Customers without a name come last.</param>
/// <param name="Total">How many customers match on all pages together.</param>
/// <param name="Page">The page that this is, which can differ from the one that was asked for.</param>
public sealed record CustomerSearchPage(IReadOnlyList<CustomerSummary> Customers, int Total, int Page)
{
    public const int Size = 20;

    /// <summary>At least 1, also when nothing matches.</summary>
    public int PageCount => PageCountFor(Total);

    public static int PageCountFor(int total) => Math.Max(1, (total + Size - 1) / Size);
}

/// <summary>Only what is needed to recognise a customer. Keep it that way, because this is private.</summary>
/// <param name="FirstName">Null for an account that was created before registration asked for it.</param>
/// <param name="LastName">Null in the same case as <paramref name="FirstName"/>.</param>
public sealed record CustomerSummary(
    string? FirstName, string? LastName, string Email, bool IsBorrower, bool IsInvestor);

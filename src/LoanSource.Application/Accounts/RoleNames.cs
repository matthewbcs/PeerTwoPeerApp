namespace LoanSource.Application.Accounts;

/// <summary>The roles that an account can have. Use these instead of writing a role name as text.</summary>
public static class RoleNames
{
    public const string Borrower = "Borrower";

    public const string Investor = "Investor";

    public const string Admin = "Admin";

    /// <summary>Every role. The application creates the ones that the database does not have yet.</summary>
    public static IReadOnlyList<string> All { get; } = [Borrower, Investor, Admin];
}

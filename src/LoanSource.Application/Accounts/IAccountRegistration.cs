namespace LoanSource.Application.Accounts;

/// <summary>Creates accounts for new borrowers and investors.</summary>
public interface IAccountRegistration
{
    /// <summary>
    /// Creates the user with the role and the profile for the account type. Either all three are saved or none.
    /// The names are saved on the profile, without spaces around them.
    /// An unexpected failure, such as a lost database connection, is thrown.
    /// </summary>
    Task<RegistrationResult> RegisterAsync(
        AccountType accountType, string email, string password, string firstName, string lastName,
        CancellationToken cancellationToken = default);
}

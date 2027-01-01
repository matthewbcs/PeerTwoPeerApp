namespace LoanSource.Application.Accounts;

/// <summary>Checks that new accounts belong to the person who can read their email.</summary>
public interface IEmailConfirmation
{
    /// <summary>
    /// Asks for a confirmation link to be emailed, and returns at once. Nothing is sent when there is no account
    /// with this address, when it is already confirmed, or when it was sent a link less than a minute ago. The
    /// caller is not told, and cannot tell by the time it takes, because that would show which accounts exist.
    /// </summary>
    /// <param name="confirmationPage">The full address of the page that the link opens, without a query string.</param>
    void QueueEmail(string email, Uri confirmationPage);

    /// <summary>Confirms the account's email address if the link's values are valid, unexpired and not used before.</summary>
    /// <returns>False in every other case. It does not say why, or whether the account exists.</returns>
    Task<bool> ConfirmAsync(string? userId, string? token);
}

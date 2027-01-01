namespace LoanSource.Application.Accounts;

/// <summary>Lets people who forgot their password set a new one, through a link sent to their email address.</summary>
public interface IPasswordReset
{
    /// <summary>
    /// Asks for a reset link to be emailed, and returns at once. Nothing is sent when there is no account with this
    /// address, when its address is not confirmed, or when it was sent a reset link less than a minute ago. The
    /// caller is not told, and cannot tell by the time it takes, because that would show which accounts exist.
    /// </summary>
    /// <param name="resetPage">The full address of the page that the link opens, without a query string.</param>
    void QueueEmail(string email, Uri resetPage);

    /// <summary>Checks the link's values without using the link up.</summary>
    /// <returns>False when they are wrong, expired or used. It does not say why, or whether the account exists.</returns>
    Task<bool> IsLinkValidAsync(string? userId, string? token);

    /// <summary>Sets the new password if the link's values are valid. After that the link no longer works.</summary>
    Task<PasswordResetResult> ResetAsync(string? userId, string? token, string newPassword);
}

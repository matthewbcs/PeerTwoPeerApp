namespace LoanSource.Application.Email;

/// <summary>Sends account emails, such as an email verification or password reset link.</summary>
public interface IEmailSender
{
    /// <summary>Returns when the email provider has accepted the email. That does not prove it was delivered.</summary>
    /// <exception cref="EmailDeliveryException">
    /// The email settings are missing or not valid, or the provider did not accept the email.
    /// </exception>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

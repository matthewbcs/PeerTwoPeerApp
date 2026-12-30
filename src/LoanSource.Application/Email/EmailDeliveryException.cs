namespace LoanSource.Application.Email;

/// <summary>
/// An email could not be sent. The message is safe to log: it never contains an email address, any part of the
/// email, or a password.
/// </summary>
public sealed class EmailDeliveryException(string message) : Exception(message);

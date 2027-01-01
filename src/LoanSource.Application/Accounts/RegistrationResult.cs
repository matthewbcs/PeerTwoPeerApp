namespace LoanSource.Application.Accounts;

public enum RegistrationStatus
{
    /// <summary>The account was created.</summary>
    Created,

    /// <summary>An account with this email address exists. It was not changed. Do not tell the visitor.</summary>
    EmailInUse,

    /// <summary>The password does not meet the rules. The messages say what is missing.</summary>
    PasswordRejected,

    /// <summary>The email address cannot be used.</summary>
    EmailRejected
}

/// <param name="PasswordErrors">Messages that can be shown to the visitor. Empty for every other status.</param>
public sealed record RegistrationResult(RegistrationStatus Status, IReadOnlyList<string> PasswordErrors)
{
    public RegistrationResult(RegistrationStatus status) : this(status, [])
    {
    }
}

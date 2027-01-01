namespace LoanSource.Application.Accounts;

public enum PasswordResetStatus
{
    /// <summary>The new password is set.</summary>
    Succeeded,

    /// <summary>The link is wrong, expired or used. Do not tell the visitor which.</summary>
    LinkRejected,

    /// <summary>The password does not meet the rules. The messages say what is missing. The link still works.</summary>
    PasswordRejected
}

/// <param name="PasswordErrors">Messages that can be shown to the visitor. Empty for every other status.</param>
public sealed record PasswordResetResult(PasswordResetStatus Status, IReadOnlyList<string> PasswordErrors)
{
    public PasswordResetResult(PasswordResetStatus status) : this(status, [])
    {
    }
}

namespace LoanSource.Domain.Profiles;

/// <summary>
/// Marks a user account as an investor. Onboarding adds the investor's details here.
/// </summary>
public class InvestorProfile
{
    /// <summary>The user's ID. It also identifies the profile, because a user has at most one.</summary>
    public required string UserId { get; init; }

    /// <summary>
    /// The customer's real first name. Private: never show it to another customer.
    /// It is never the investor's display name, which other people may see and which needs a field of its own.
    /// Null for an account that was created before registration asked for it.
    /// </summary>
    public string? FirstName { get; set; }

    /// <summary>The customer's real last name. The same rules apply as for <see cref="FirstName"/>.</summary>
    public string? LastName { get; set; }

    /// <summary>Set by the database when the profile is first saved.</summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>Set by the code that changes the profile. Null until the first change.</summary>
    public DateTime? UpdatedAtUtc { get; set; }
}

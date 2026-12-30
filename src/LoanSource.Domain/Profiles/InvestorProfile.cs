namespace LoanSource.Domain.Profiles;

/// <summary>
/// Marks a user account as an investor. Onboarding adds the investor's details here.
/// </summary>
public class InvestorProfile
{
    /// <summary>The user's ID. It also identifies the profile, because a user has at most one.</summary>
    public required string UserId { get; init; }

    /// <summary>Set by the database when the profile is first saved.</summary>
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>Set by the code that changes the profile. Null until the first change.</summary>
    public DateTime? UpdatedAtUtc { get; set; }
}

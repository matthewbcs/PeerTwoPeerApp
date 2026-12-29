using Microsoft.AspNetCore.Identity;

namespace LoanSource.Infrastructure.Identity;

/// <summary>
/// A person who can sign in. <see cref="IdentityUser"/> supplies the string key, email address and password hash.
/// Borrower and investor details belong in their own profiles, not here.
/// </summary>
public class ApplicationUser : IdentityUser;

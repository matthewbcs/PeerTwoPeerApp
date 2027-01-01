using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

internal sealed class PasswordReset(
    AccountEmailQueue queue, UserManager<ApplicationUser> users, TimeProvider clock, ILogger<PasswordReset> logger)
    : IPasswordReset
{
    public void QueueEmail(string email, Uri resetPage)
    {
        if (!queue.TryAdd(new AccountEmailRequest(AccountEmailKind.PasswordReset, email, resetPage)))
        {
            logger.LogWarning("A password reset email was not sent, because too many are waiting");
        }
    }

    public async Task<bool> IsLinkValidAsync(string? userId, string? token) =>
        await FindAsync(userId, token) is var (user, decoded) && await users.VerifyUserTokenAsync(
            user, users.Options.Tokens.PasswordResetTokenProvider, UserManager<ApplicationUser>.ResetPasswordTokenPurpose, decoded);

    public async Task<PasswordResetResult> ResetAsync(string? userId, string? token, string newPassword)
    {
        if (await FindAsync(userId, token) is not var (user, decoded))
        {
            return new PasswordResetResult(PasswordResetStatus.LinkRejected);
        }

        // This also changes the security stamp, which makes every earlier link fail and ends sessions elsewhere.
        var result = await users.ResetPasswordAsync(user, decoded, newPassword);
        if (!result.Succeeded)
        {
            return Refused(result);
        }

        logger.LogInformation("Reset the password of account {UserId}", user.Id);
        await EndLockoutAsync(user);
        return new PasswordResetResult(PasswordResetStatus.Succeeded);
    }

    /// <summary>
    /// People often ask for a new password after too many wrong ones. Without this, the new one would not work
    /// until the lockout ends. A longer lockout was not caused by wrong passwords, so it stays.
    /// </summary>
    private async Task EndLockoutAsync(ApplicationUser user)
    {
        if (user.LockoutEnd > clock.GetUtcNow() + users.Options.Lockout.DefaultLockoutTimeSpan)
        {
            return;
        }

        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
    }

    private async Task<(ApplicationUser User, string Token)?> FindAsync(string? userId, string? token) =>
        !string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(token)
        && AccountLinkToken.Decode(token) is { } decoded && await users.FindByIdAsync(userId) is { } user
            ? (user, decoded)
            : null;

    private static PasswordResetResult Refused(IdentityResult result)
    {
        var codes = result.Errors.Select(error => error.Code).ToList();

        // Identity checks the link first, so only someone with a valid link gets this answer.
        if (codes.All(code => code.StartsWith("Password", StringComparison.Ordinal)))
        {
            return new PasswordResetResult(
                PasswordResetStatus.PasswordRejected, result.Errors.Select(error => error.Description).ToList());
        }

        // The second code means that the account changed at the same moment, such as when a form is sent twice.
        if (codes.Any(code => code is nameof(IdentityErrorDescriber.InvalidToken) or nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            return new PasswordResetResult(PasswordResetStatus.LinkRejected);
        }

        throw new InvalidOperationException($"A password could not be reset. {string.Join(", ", codes)}");
    }
}

using LoanSource.Application.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

internal sealed class EmailConfirmation(
    AccountEmailQueue queue, UserManager<ApplicationUser> users, ILogger<EmailConfirmation> logger)
    : IEmailConfirmation
{
    public void QueueEmail(string email, Uri confirmationPage)
    {
        if (!queue.TryAdd(new AccountEmailRequest(AccountEmailKind.Confirmation, email, confirmationPage)))
        {
            logger.LogWarning("A confirmation email was not sent, because too many are waiting");
        }
    }

    public async Task<bool> ConfirmAsync(string? userId, string? token)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token) || AccountLinkToken.Decode(token) is not { } decoded)
        {
            return false;
        }

        // Identity accepts a token until it expires, also after it was used. This check makes it work only once.
        if (await users.FindByIdAsync(userId) is not { EmailConfirmed: false } user)
        {
            return false;
        }

        if (!(await users.ConfirmEmailAsync(user, decoded)).Succeeded)
        {
            return false;
        }

        logger.LogInformation("Confirmed the email address of account {UserId}", user.Id);
        return true;
    }
}

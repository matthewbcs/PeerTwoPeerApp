using System.Net;
using LoanSource.Application.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

/// <summary>
/// Looks up accounts and sends them links by email, outside the request. A page that did this itself would
/// answer more slowly for an address that has an account, which would show that it exists.
/// </summary>
internal sealed class AccountEmailWorker(
    AccountEmailQueue queue, IServiceScopeFactory scopes, IEmailSender emailSender, IMemoryCache cache,
    ILogger<AccountEmailWorker> logger) : BackgroundService
{
    /// <summary>Keeps someone from filling another person's mailbox.</summary>
    private static readonly TimeSpan TimeBetweenEmails = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await HandleAsync(request, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // One failure must not stop the emails after it. The person can ask for another link.
                logger.LogError(exception, "An account email could not be sent ({Kind})", request.Kind);
            }
        }
    }

    private async Task HandleAsync(AccountEmailRequest request, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // New accounts need a confirmation link. Only confirmed ones can reset their password, because the others
        // cannot sign in with a new one either.
        var mustBeConfirmed = request.Kind == AccountEmailKind.PasswordReset;
        if (await users.FindByEmailAsync(request.Email) is not { } user || user.EmailConfirmed != mustBeConfirmed)
        {
            return;
        }

        var recentlySent = (typeof(AccountEmailWorker), request.Kind, user.Id);
        if (cache.TryGetValue(recentlySent, out _))
        {
            return;
        }

        var token = AccountLinkToken.Encode(request.Kind == AccountEmailKind.PasswordReset
            ? await users.GeneratePasswordResetTokenAsync(user)
            : await users.GenerateEmailConfirmationTokenAsync(user));
        var link = $"{request.Page}?userId={Uri.EscapeDataString(user.Id)}&token={token}";
        var email = request.Kind == AccountEmailKind.PasswordReset
            ? CreatePasswordResetEmail(user.Email!, link)
            : CreateConfirmationEmail(user.Email!, link);
        await emailSender.SendAsync(email, cancellationToken);

        cache.Set(recentlySent, true, TimeBetweenEmails);
        logger.LogInformation("Sent an account email ({Kind}) for account {UserId}", request.Kind, user.Id);
    }

    private static EmailMessage CreateConfirmationEmail(string to, string link) => new(
        to,
        "Confirm your email address",
        $"""
        Thank you for registering. Open this link to confirm your email address:

        {link}

        The link works once, for 24 hours. After that, you can ask for a new one on the sign-in page.

        If you did not register, ignore this email. Nobody can sign in to the account unless you confirm it.
        """,
        $"""
        <p>Thank you for registering. Open this link to confirm your email address:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Confirm your email address</a></p>
        <p>The link works once, for 24 hours. After that, you can ask for a new one on the sign-in page.</p>
        <p>If you did not register, ignore this email. Nobody can sign in to the account unless you confirm it.</p>
        """);

    private static EmailMessage CreatePasswordResetEmail(string to, string link) => new(
        to,
        "Reset your password",
        $"""
        Someone asked to reset the password of your account. Open this link to set a new one:

        {link}

        The link works once, for 24 hours. After that, you can ask for a new one on the sign-in page.

        If you did not ask for this, ignore this email. Your password stays the same.
        """,
        $"""
        <p>Someone asked to reset the password of your account. Open this link to set a new one:</p>
        <p><a href="{WebUtility.HtmlEncode(link)}">Reset your password</a></p>
        <p>The link works once, for 24 hours. After that, you can ask for a new one on the sign-in page.</p>
        <p>If you did not ask for this, ignore this email. Your password stays the same.</p>
        """);
}

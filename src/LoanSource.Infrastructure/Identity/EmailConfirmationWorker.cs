using System.Net;
using LoanSource.Application.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoanSource.Infrastructure.Identity;

/// <summary>
/// Looks up accounts and sends their confirmation emails, outside the request. A page that did this itself would
/// answer more slowly for an address that has an account, which would show that it exists.
/// </summary>
internal sealed class EmailConfirmationWorker(
    EmailConfirmationQueue queue, IServiceScopeFactory scopes, IEmailSender emailSender, IMemoryCache cache,
    ILogger<EmailConfirmationWorker> logger) : BackgroundService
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
                logger.LogError(exception, "A confirmation email could not be sent");
            }
        }
    }

    private async Task HandleAsync(EmailConfirmationRequest request, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if (await users.FindByEmailAsync(request.Email) is not { EmailConfirmed: false } user)
        {
            return;
        }

        var recentlySent = (typeof(EmailConfirmationWorker), user.Id);
        if (cache.TryGetValue(recentlySent, out _))
        {
            return;
        }

        var token = EmailConfirmation.EncodeToken(await users.GenerateEmailConfirmationTokenAsync(user));
        var link = $"{request.ConfirmationPage}?userId={Uri.EscapeDataString(user.Id)}&token={token}";
        await emailSender.SendAsync(CreateEmail(user.Email!, link), cancellationToken);

        cache.Set(recentlySent, true, TimeBetweenEmails);
        logger.LogInformation("Sent a confirmation email for account {UserId}", user.Id);
    }

    private static EmailMessage CreateEmail(string to, string link) => new(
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
}

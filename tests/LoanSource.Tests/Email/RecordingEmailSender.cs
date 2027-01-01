using System.Collections.Concurrent;
using LoanSource.Application.Email;

namespace LoanSource.Tests.Email;

/// <summary>Keeps emails in memory instead of sending them. For tests of pages that send an email.</summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    /// <summary>Waits for the first email to this address, because confirmation emails are sent in the background.</summary>
    public async Task<EmailMessage> WaitForAsync(string to)
    {
        var giveUp = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            if (Sent.FirstOrDefault(message => message.To == to) is { } found)
            {
                return found;
            }

            Assert.True(DateTime.UtcNow < giveUp, "The email was not sent within 15 seconds.");
            await Task.Delay(20);
        }
    }

    /// <summary>The confirmation link in an email.</summary>
    public static Uri LinkIn(EmailMessage message) =>
        new(Assert.Single(message.TextBody.Split('\n'), line => line.StartsWith("http")).Trim());

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }
}

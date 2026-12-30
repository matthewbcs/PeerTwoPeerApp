using System.Collections.Concurrent;
using LoanSource.Application.Email;

namespace LoanSource.Tests.Email;

/// <summary>Keeps emails in memory instead of sending them. For tests of pages that send an email.</summary>
internal sealed class RecordingEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }
}

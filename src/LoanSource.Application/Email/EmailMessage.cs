namespace LoanSource.Application.Email;

/// <summary>An email to one person. The sender address comes from the settings.</summary>
/// <remarks>
/// This is a class, not a record, on purpose. A record's ToString includes every value, so logging one by
/// mistake would write the address and any link in the body to the logs.
/// </remarks>
public sealed class EmailMessage
{
    /// <param name="to">The email address only, without a name.</param>
    /// <param name="subject">One line of text.</param>
    /// <param name="textBody">Shown by email programs that do not show HTML.</param>
    /// <param name="htmlBody">Optional. Encode any value that a user typed before adding it.</param>
    public EmailMessage(string to, string subject, string textBody, string? htmlBody = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(textBody);

        // A line break could be used to add extra headers to the email.
        if (subject.AsSpan().ContainsAny('\r', '\n'))
        {
            throw new ArgumentException("The subject must be a single line.", nameof(subject));
        }

        To = to;
        Subject = subject;
        TextBody = textBody;
        HtmlBody = htmlBody;
    }

    public string To { get; }

    public string Subject { get; }

    public string TextBody { get; }

    public string? HtmlBody { get; }
}

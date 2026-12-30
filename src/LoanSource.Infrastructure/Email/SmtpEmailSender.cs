using System.Net.Sockets;
using LoanSource.Application.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LoanSource.Infrastructure.Email;

/// <summary>
/// Sends each email over its own SMTP connection. It does not log: the caller, or the application's error
/// handling, logs the exception once.
/// </summary>
internal sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = ReadSettings();
        using var email = CreateEmail(message, settings);
        using var client = new SmtpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        var step = "connecting to the server";
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, ToSocketOptions(settings.Security), timeout.Token);

            if (settings.HasCredentials)
            {
                step = "signing in to the server";
                await client.AuthenticateAsync(settings.Username!, settings.Password!, timeout.Token);
            }

            step = "sending the email";
            await client.SendAsync(email, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The original exception is left out on purpose. Its message can repeat what the server said, which
            // often includes the recipient's address, and it would be logged with this one.
            throw new EmailDeliveryException(
                $"The email could not be sent. It failed while {step}: {Describe(exception)}. See Docs/Email.md.");
        }

        // The server has accepted the email by now, so a problem while saying goodbye is not a failure. Reporting
        // one could make the caller send the email again.
        try
        {
            await client.DisconnectAsync(quit: true, timeout.Token);
        }
        catch (Exception)
        {
            // Disposing the client closes the connection.
        }
    }

    private SmtpOptions ReadSettings()
    {
        try
        {
            return options.Value;
        }
        catch (OptionsValidationException exception)
        {
            throw new EmailDeliveryException(
                $"The email settings are not valid. {string.Join(" ", exception.Failures)} See Docs/Email.md.");
        }
        catch (InvalidOperationException)
        {
            // The value could not be read as a number or as one of the allowed names.
            throw new EmailDeliveryException(
                "The email settings are not valid. Smtp:Port must be a number, and Smtp:Security must be StartTls, " +
                "Tls or None. See Docs/Email.md.");
        }
    }

    private static MimeMessage CreateEmail(EmailMessage message, SmtpOptions settings)
    {
        if (!SmtpOptions.TryParseAddress(message.To, out var to))
        {
            throw new EmailDeliveryException("The email could not be sent. The recipient's email address is not valid.");
        }

        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        email.To.Add(to);
        email.Subject = message.Subject;
        email.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();
        return email;
    }

    // MailKit's own "auto" options can fall back to an unencrypted connection, so they are not used.
    private static SecureSocketOptions ToSocketOptions(SmtpSecurity security) => security switch
    {
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.Tls => SecureSocketOptions.SslOnConnect,
        SmtpSecurity.None => SecureSocketOptions.None,
        _ => throw new ArgumentOutOfRangeException(nameof(security))
    };

    /// <summary>Explains a failure using only text written here and standard error codes.</summary>
    private static string Describe(Exception exception) => exception switch
    {
        OperationCanceledException => $"no answer within {Timeout.TotalSeconds:0} seconds",
        AuthenticationException => "the server refused the user name or password",
        SslHandshakeException => "a secure connection could not be set up, or the server's certificate is not trusted",
        SmtpCommandException refused => $"the server refused it with SMTP status {(int)refused.StatusCode}",
        SocketException socket => $"network error {socket.SocketErrorCode}",
        NotSupportedException => "the server does not support the sign-in or encryption that the settings ask for",
        _ => exception.GetType().Name
    };
}

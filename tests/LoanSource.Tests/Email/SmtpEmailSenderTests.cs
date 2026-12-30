using System.Net;
using System.Net.Sockets;
using LoanSource.Application.Email;
using LoanSource.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LoanSource.Tests.Email;

/// <summary>Sends emails to an SMTP server inside the test. Nothing leaves the machine.</summary>
public class SmtpEmailSenderTests
{
    private const string Recipient = "borrower@example.com";
    private const string Link = "https://loansource.example/reset?token=secret-token";

    private static readonly EmailMessage Message =
        new(Recipient, "Reset your password", $"Open {Link}", $"<p>Open <b>{Link}</b></p>");

    [Fact]
    public async Task Email_ReachesTheServerWithTheConfiguredSender()
    {
        await using var server = new FakeSmtpServer();

        await CreateSender(server.Port).SendAsync(Message);

        Assert.Contains("MAIL FROM:<no-reply@loansource.example>", server.Received);
        Assert.Contains($"RCPT TO:<{Recipient}>", server.Received);
        Assert.Contains("From: LoanSource <no-reply@loansource.example>", server.Received);
        Assert.Contains("Subject: Reset your password", server.Received);
        Assert.Contains("Content-Type: text/plain", server.Received);
        Assert.Contains("Content-Type: text/html", server.Received);
        Assert.Contains("<p>Open <b>", server.Received);
    }

    [Fact]
    public async Task RefusedRecipient_IsReportedWithoutPersonalData()
    {
        await using var server = new FakeSmtpServer { RecipientReply = $"550 {Recipient} does not exist" };

        var exception = await SendAndFailAsync(CreateSender(server.Port));

        Assert.Contains("SMTP status 550", exception.Message);
        Assert.DoesNotContain("DATA", server.Received);
    }

    [Fact]
    public async Task UnreachableServer_IsReported()
    {
        // Takes a free port, then stops listening on it.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var exception = await SendAndFailAsync(CreateSender(port));

        Assert.Contains("connecting to the server: network error ConnectionRefused", exception.Message);
    }

    [Fact]
    public async Task ServerWithoutEncryption_NeverReceivesThePasswordOrTheEmail()
    {
        await using var server = new FakeSmtpServer();
        var sender = CreateSender(
            server.Port, ("Security", "StartTls"), ("Username", "user"), ("Password", "secret-password"));

        var exception = await SendAndFailAsync(sender);

        Assert.Contains("does not support the sign-in or encryption", exception.Message);
        Assert.DoesNotContain("AUTH", server.Received);
        Assert.DoesNotContain("MAIL FROM", server.Received);
    }

    [Fact]
    public async Task ConnectionLostAfterTheEmailWasAccepted_IsNotAFailure()
    {
        await using var server = new FakeSmtpServer { DropsConnectionAfterEmail = true };

        await CreateSender(server.Port).SendAsync(Message);

        Assert.Contains("Subject: Reset your password", server.Received);
    }

    [Fact]
    public async Task Cancelling_StopsWaitingForTheServer()
    {
        await using var server = new FakeSmtpServer { IsSilent = true };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateSender(server.Port).SendAsync(Message, cancellation.Token));
    }

    [Theory]
    [InlineData("not-an-address")]
    [InlineData("a@example.com, b@example.com")]
    [InlineData("Someone <a@example.com>")]
    [InlineData("a@example.com\r\nBcc: b@example.com")]
    public async Task InvalidRecipient_IsRefusedWithoutRepeatingIt(string recipient)
    {
        await using var server = new FakeSmtpServer();

        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(
            () => CreateSender(server.Port).SendAsync(new EmailMessage(recipient, "Subject", "Body")));

        Assert.Contains("recipient's email address is not valid", exception.Message);
        Assert.DoesNotContain(recipient, exception.ToString());
        Assert.Empty(server.Received);
    }

    [Theory]
    [InlineData("Host", "", "Smtp:Host is missing")]
    [InlineData("Port", "0", "Smtp:Port must be")]
    [InlineData("Port", "abc", "Smtp:Port must be")]
    [InlineData("Security", "Sometimes", "Smtp:Security must be")]
    [InlineData("Security", "9", "Smtp:Security must be")]
    [InlineData("FromAddress", "", "Smtp:FromAddress is missing")]
    [InlineData("FromAddress", "not-an-address", "Smtp:FromAddress must be")]
    [InlineData("Username", "user", "Set both Smtp:Username and Smtp:Password")]
    [InlineData("Password", "secret-password", "Set both Smtp:Username and Smtp:Password")]
    public async Task InvalidSetting_IsNamedWhenSending(string setting, string value, string expected)
    {
        var exception = await SendAndFailAsync(CreateSender(2525, (setting, value)));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public async Task Password_CannotBeSentUnencrypted()
    {
        var sender = CreateSender(2525, ("Username", "user"), ("Password", "secret-password"));

        var exception = await SendAndFailAsync(sender);

        Assert.Contains("Smtp:Security cannot be None", exception.Message);
    }

    /// <summary>Also checks that nothing secret or personal is in the exception, because it will be logged.</summary>
    private static async Task<EmailDeliveryException> SendAndFailAsync(IEmailSender sender)
    {
        var exception = await Assert.ThrowsAsync<EmailDeliveryException>(() => sender.SendAsync(Message));

        Assert.DoesNotContain(Recipient, exception.ToString());
        Assert.DoesNotContain("secret-", exception.ToString());
        return exception;
    }

    /// <summary>Uses the application's own registration, with settings that work unless a test changes them.</summary>
    private static IEmailSender CreateSender(int port, params (string Name, string Value)[] changes)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Smtp:Host"] = "127.0.0.1",
            ["Smtp:Port"] = $"{port}",
            ["Smtp:Security"] = "None",
            ["Smtp:FromAddress"] = "no-reply@loansource.example",
            ["Smtp:FromName"] = "LoanSource"
        };
        foreach (var (name, value) in changes)
        {
            settings[$"Smtp:{name}"] = value;
        }

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddInfrastructure()
            .BuildServiceProvider()
            .GetRequiredService<IEmailSender>();
    }
}

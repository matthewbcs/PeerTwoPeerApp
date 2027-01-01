using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace LoanSource.Tests.Email;

/// <summary>
/// A small SMTP server inside the test. It keeps what it receives and never passes an email on. It does not
/// offer encryption or sign-in.
/// </summary>
internal sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentQueue<string> _received = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _running;

    public FakeSmtpServer()
    {
        _listener.Start();
        _running = RunAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Sent when the client names the recipient. Set it to an SMTP error to refuse the email.</summary>
    public string RecipientReply { get; init; } = "250 OK";

    /// <summary>Closes the connection after accepting the email, instead of saying goodbye properly.</summary>
    public bool DropsConnectionAfterEmail { get; init; }

    /// <summary>Never answers, not even with a greeting.</summary>
    public bool IsSilent { get; init; }

    /// <summary>Every line the client sent, including the email itself.</summary>
    public string Received => string.Join('\n', _received);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _running;
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await AnswerAsync(client.GetStream());
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or SocketException
            || (exception is InvalidOperationException && _stop.IsCancellationRequested))
        {
            // The test has finished, which can stop the listener just before it waits again, or the client closed
            // the connection.
        }
    }

    private async Task AnswerAsync(NetworkStream stream)
    {
        if (IsSilent)
        {
            await Task.Delay(Timeout.Infinite, _stop.Token);
        }

        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 fake ready");

        var inEmail = false;
        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            _received.Enqueue(line);

            if (inEmail)
            {
                if (line != ".")
                {
                    continue;
                }

                inEmail = false;
                await writer.WriteLineAsync("250 Accepted");
                if (DropsConnectionAfterEmail)
                {
                    return;
                }

                continue;
            }

            switch (line.Split(' ')[0].ToUpperInvariant())
            {
                case "RCPT":
                    await writer.WriteLineAsync(RecipientReply);
                    break;
                case "DATA":
                    inEmail = true;
                    await writer.WriteLineAsync("354 Go ahead");
                    break;
                case "QUIT":
                    await writer.WriteLineAsync("221 Bye");
                    return;
                default:
                    await writer.WriteLineAsync("250 OK");
                    break;
            }
        }
    }
}

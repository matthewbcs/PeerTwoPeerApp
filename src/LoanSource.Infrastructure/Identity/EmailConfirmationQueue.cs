using System.Threading.Channels;

namespace LoanSource.Infrastructure.Identity;

/// <remarks>A class, not a record, so that logging one by mistake does not write the address to the logs.</remarks>
internal sealed class EmailConfirmationRequest(string email, Uri confirmationPage)
{
    public string Email { get; } = email;

    public Uri ConfirmationPage { get; } = confirmationPage;
}

/// <summary>Requests that <see cref="EmailConfirmationWorker"/> has yet to handle. They are lost when the application stops.</summary>
internal sealed class EmailConfirmationQueue
{
    // The limit keeps a flood of requests from using up the memory.
    private readonly Channel<EmailConfirmationRequest> _requests =
        Channel.CreateBounded<EmailConfirmationRequest>(1000);

    /// <summary>Returns false when the queue is full.</summary>
    public bool TryAdd(EmailConfirmationRequest request) => _requests.Writer.TryWrite(request);

    public IAsyncEnumerable<EmailConfirmationRequest> ReadAllAsync(CancellationToken cancellationToken) =>
        _requests.Reader.ReadAllAsync(cancellationToken);
}

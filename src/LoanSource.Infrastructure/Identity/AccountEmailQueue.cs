using System.Threading.Channels;

namespace LoanSource.Infrastructure.Identity;

internal enum AccountEmailKind
{
    /// <summary>A link that confirms the email address of a new account.</summary>
    Confirmation,

    /// <summary>A link that sets a new password.</summary>
    PasswordReset
}

/// <remarks>A class, not a record, so that logging one by mistake does not write the address to the logs.</remarks>
internal sealed class AccountEmailRequest(AccountEmailKind kind, string email, Uri page)
{
    public AccountEmailKind Kind { get; } = kind;

    public string Email { get; } = email;

    /// <summary>The full address of the page that the link opens, without a query string.</summary>
    public Uri Page { get; } = page;
}

/// <summary>Requests that <see cref="AccountEmailWorker"/> has yet to handle. They are lost when the application stops.</summary>
internal sealed class AccountEmailQueue
{
    // The limit keeps a flood of requests from using up the memory.
    private readonly Channel<AccountEmailRequest> _requests =
        Channel.CreateBounded<AccountEmailRequest>(1000);

    /// <summary>Returns false when the queue is full.</summary>
    public bool TryAdd(AccountEmailRequest request) => _requests.Writer.TryWrite(request);

    public IAsyncEnumerable<AccountEmailRequest> ReadAllAsync(CancellationToken cancellationToken) =>
        _requests.Reader.ReadAllAsync(cancellationToken);
}

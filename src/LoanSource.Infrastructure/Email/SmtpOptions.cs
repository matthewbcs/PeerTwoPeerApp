using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using MimeKit;

namespace LoanSource.Infrastructure.Email;

/// <summary>
/// The "Smtp" section of the configuration. Checked when an email is sent, not at startup, so the application
/// runs without an email provider. Messages name the setting but never include its value.
/// </summary>
public sealed class SmtpOptions : IValidatableObject
{
    public const string SectionName = "Smtp";

    [Required(ErrorMessage = "Smtp:Host is missing.")]
    public string Host { get; init; } = "";

    [Range(1, 65535, ErrorMessage = "Smtp:Port must be between 1 and 65535.")]
    public int Port { get; init; }

    [EnumDataType(typeof(SmtpSecurity), ErrorMessage = "Smtp:Security must be StartTls, Tls or None.")]
    public SmtpSecurity Security { get; init; }

    [Required(ErrorMessage = "Smtp:FromAddress is missing.")]
    public string FromAddress { get; init; } = "";

    /// <summary>Optional. The name shown next to the sender address.</summary>
    public string? FromName { get; init; }

    /// <summary>Leave the user name and password out for a server that needs no sign-in.</summary>
    public string? Username { get; init; }

    public string? Password { get; init; }

    public bool HasCredentials => !string.IsNullOrWhiteSpace(Username);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!TryParseAddress(FromAddress, out _))
        {
            yield return new ValidationResult("Smtp:FromAddress must be a single email address.");
        }

        if (HasCredentials == string.IsNullOrWhiteSpace(Password))
        {
            yield return new ValidationResult("Set both Smtp:Username and Smtp:Password, or neither.");
        }

        if (HasCredentials && Security == SmtpSecurity.None)
        {
            yield return new ValidationResult(
                "Smtp:Security cannot be None with a user name and password, because they would be sent unencrypted.");
        }
    }

    /// <summary>Accepts one plain address. Rejects lists and "Name &lt;address&gt;".</summary>
    internal static bool TryParseAddress(string value, [NotNullWhen(true)] out MailboxAddress? address) =>
        MailboxAddress.TryParse(value, out address) && address.Address == value && value.Contains('@');
}

/// <summary>How the connection to the SMTP server is encrypted.</summary>
public enum SmtpSecurity
{
    /// <summary>Starts unencrypted, then must switch to TLS before anything is sent. Usually port 587.</summary>
    StartTls,

    /// <summary>Encrypted from the start. Usually port 465.</summary>
    Tls,

    /// <summary>Not encrypted. Only for a mail catcher on your own machine.</summary>
    None
}

using System.Buffers.Text;
using System.Text;

namespace LoanSource.Infrastructure.Identity;

/// <summary>Identity's tokens contain characters that some email programs break in a link. This replaces them.</summary>
internal static class AccountLinkToken
{
    public static string Encode(string token) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));

    /// <summary>Returns null when the value is not one that <see cref="Encode"/> made.</summary>
    public static string? Decode(string token)
    {
        try
        {
            return Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

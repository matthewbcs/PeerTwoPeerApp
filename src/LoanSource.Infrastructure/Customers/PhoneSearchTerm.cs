namespace LoanSource.Infrastructure.Customers;

/// <summary>
/// Makes a typed phone number comparable with the saved ones, which can be written in any way. So 07700 900123 also
/// finds +44 7700 900123, and the other way round.
/// </summary>
internal static class PhoneSearchTerm
{
    private const int MinDigits = 3;

    /// <summary>The digits to look for, or null when the text is not a phone number or a part of one.</summary>
    public static string? DigitsIn(string term)
    {
        term = term.Trim();
        if (!term.All(character => char.IsAsciiDigit(character) || char.IsWhiteSpace(character) || "+-().".Contains(character)))
        {
            return null;
        }

        var digits = string.Concat(term.Where(char.IsAsciiDigit));
        if (digits.Length < MinDigits)
        {
            return null;
        }

        // Leaves out the start that differs between the two ways to write a British number.
        var number = digits;
        if (term.StartsWith('+') && digits.StartsWith("44", StringComparison.Ordinal))
        {
            number = digits[2..];
        }
        else if (digits.StartsWith("0044", StringComparison.Ordinal))
        {
            number = digits[4..];
        }

        number = number.TrimStart('0');
        return number.Length < MinDigits ? digits : number;
    }
}

using System.Text.RegularExpressions;

namespace Attendance.Domain.Cards;

public static partial class CardIdentifier
{
    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A card identifier is required.", nameof(value));
        }

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length is < 2 or > 128 || !CardPattern().IsMatch(normalized))
        {
            throw new ArgumentException("Card identifier must contain only letters, digits, ':' or '-'.", nameof(value));
        }

        return normalized;
    }

    [GeneratedRegex("^[A-Z0-9:-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex CardPattern();
}

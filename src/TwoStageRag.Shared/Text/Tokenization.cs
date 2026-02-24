using System.Text;
using System.Text.RegularExpressions;

namespace TwoStageRag.Shared.Text;

internal static partial class Tokenization
{
    [GeneratedRegex("\\s+")]
    private static partial Regex WhitespaceRegex();

    public static IReadOnlyList<string> SplitWords(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<string>();
        }

        var normalized = Normalize(value);
        return WhitespaceRegex()
            .Split(normalized)
            .Where(static token => token.Length > 0)
            .ToArray();
    }

    public static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch) || ch is '-' or '\'' or '.' or '#' or '+')
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
            else
            {
                builder.Append(' ');
            }
        }

        return WhitespaceRegex().Replace(builder.ToString(), " ").Trim();
    }

    public static int EstimateTokens(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        // Cheap local approximation for budgeting.
        return SplitWords(value).Count;
    }
}

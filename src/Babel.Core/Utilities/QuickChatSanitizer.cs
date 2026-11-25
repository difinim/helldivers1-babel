namespace Babel.Core.Utilities;

public static class QuickChatSanitizer
{
    /// <summary>
    /// Replaces characters from extended UTF-8 or UTF-16 (surrogate pairs / supplementary plane code points > 0xFFFF)
    /// with '?' in quick chat and dialer message inputs.
    /// </summary>
    public static string SanitizeInput(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            if (char.IsHighSurrogate(c))
            {
                if (i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
                {
                    // Valid surrogate pair (code point > 0xFFFF, 4-byte sequence in UTF-8)
                    sb.Append('?');
                    i++; // Consume low surrogate
                }
                else
                {
                    // Isolated high surrogate
                    sb.Append('?');
                }
            }
            else if (char.IsLowSurrogate(c))
            {
                // Isolated low surrogate
                sb.Append('?');
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}

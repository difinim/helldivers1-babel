namespace Babel.Core.Utilities;

public static class QuickChatSanitizer
{
    /// <summary>
    /// Sanitizes quick chat and dialer message inputs.
    /// Preserves all non-surrogate characters in the Basic Multilingual Plane (U+0000 through U+FFFF),
    /// including Western accents, Cyrillic, Greek, Arabic, Thai, Devanagari, Georgian (U+10D0 'ა'),
    /// CJK, Korean Hangul (U+AC00-D7A3), CJK compatibility symbols (U+FE30-FE4F '﹏︻︵'),
    /// and fullwidth symbols (U+FF00-FFEF '＾').
    ///
    /// The only characters replaced with '?' are UTF-16 surrogate pairs / supplementary characters
    /// (code points > 0xFFFF, where char.IsSurrogate(c) is true, such as modern emojis).
    /// A valid surrogate pair is replaced with a single '?'.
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
                    // Valid surrogate pair (code point > 0xFFFF, e.g. modern emojis)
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
                // Non-surrogate character in BMP (U+0000 - U+FFFF)
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}

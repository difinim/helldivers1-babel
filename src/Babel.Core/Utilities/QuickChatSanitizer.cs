namespace Babel.Core.Utilities;

public static class QuickChatSanitizer
{
    /// <summary>
    /// Checks whether a character falls into the game-compatible Unicode ranges:
    /// - Whitespace / control characters: \r, \n, \t
    /// - ASCII (English, digits, symbols): U+0020 - U+007E
    /// - Western Accents (Latin-1 / Latin Extended): U+0080 - U+024F
    /// - Greek, Arabic, Thai, Devanagari, Cyrillic (U+0400 - U+04FF): U+0370 - U+0E7F
    /// - Text Emoticons / Kaomoji: U+2000 - U+33FF
    /// - CJK (Chinese, Japanese Kanji/Kana, Korean): U+3000 - U+9FFF
    /// </summary>
    public static bool IsCompatibleCharacter(char c)
    {
        // Standard allowed whitespace and newlines
        if (c is '\r' or '\n' or '\t') return true;

        // ASCII (English, digits, symbols): U+0020 - U+007E
        if (c is >= '\u0020' and <= '\u007E') return true;

        // Western Accents (Latin-1 / Latin Extended): U+0080 - U+024F
        if (c is >= '\u0080' and <= '\u024F') return true;

        // Greek, Arabic, Thai, Devanagari, Cyrillic (U+0400 - U+04FF): U+0370 - U+0E7F
        if (c is >= '\u0370' and <= '\u0E7F') return true;

        // Text Emoticons / Kaomoji (U+2000 - U+33FF) and CJK (U+3000 - U+9FFF): U+2000 - U+9FFF
        if (c is >= '\u2000' and <= '\u9FFF') return true;

        return false;
    }

    /// <summary>
    /// Sanitizes quick chat and dialer message inputs by replacing any character outside the compatible ranges
    /// (including Modern Emojis and Supplementary Plane characters U+10000 - U+10FFFF) with '?'.
    /// Surrogate pairs are replaced with a single '?'.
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
                    // Surrogate pair (U+10000 - U+10FFFF: Modern Emojis & Supplementary Plane)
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
            else if (IsCompatibleCharacter(c))
            {
                sb.Append(c);
            }
            else
            {
                // Incompatible character outside the accepted ranges
                sb.Append('?');
            }
        }

        return sb.ToString();
    }
}

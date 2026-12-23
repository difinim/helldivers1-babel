using System.Text;
using Babel.Core.Services;

namespace Babel.Core.Utilities;

/// <summary>
/// Validation outcome for an outgoing translation attempt.
/// </summary>
public readonly record struct OutgoingValidationResult(bool IsValid, bool IsHardFailure, string Reason)
{
    public static OutgoingValidationResult Valid() => new(true, false, string.Empty);
    public static OutgoingValidationResult SoftFailure(string reason) => new(false, false, reason);
    public static OutgoingValidationResult HardFailure(string reason) => new(false, true, reason);
}

/// <summary>
/// Post-translation sanity checks for outgoing chat messages to catch common LLM failures
/// (e.g., missing CJK/non-Latin script, verbatim source echoes, or untranslated diacritics).
/// </summary>
public static class OutgoingTranslationValidator
{
    private static readonly HashSet<char> NonEnglishLatinDiacritics =
    [
        'ã', 'õ', 'ç', 'ê', 'ô', 'â', 'á', 'é', 'í', 'ó', 'ú', 'à', 'ñ', 'ü',
        'Ã', 'Õ', 'Ç', 'Ê', 'Ô', 'Â', 'Á', 'É', 'Í', 'Ó', 'Ú', 'À', 'Ñ', 'Ü'
    ];

    /// <summary>
    /// Validates an outgoing translation against the target language's expected script and source text.
    /// </summary>
    public static OutgoingValidationResult Validate(
        string? originalText,
        string? translatedText,
        string? targetLanguage,
        string? userNativeLanguage)
    {
        if (string.IsNullOrWhiteSpace(translatedText))
        {
            return OutgoingValidationResult.HardFailure("EmptyTranslatedText");
        }

        if (string.IsNullOrWhiteSpace(originalText))
        {
            return OutgoingValidationResult.Valid();
        }

        string trimmedOriginal = originalText.Trim();
        string trimmedTranslated = translatedText.Trim();

        // Neutral acronyms, emojis, and pure-symbol inputs don't need strict validation
        if (IncomingTranslationHeuristics.IsAcronymAbbreviationOrEmoji(trimmedOriginal))
        {
            return OutgoingValidationResult.Valid();
        }

        // 1. Hard check: non-Latin target languages must contain at least one character in the expected script
        ExpectedScript expectedScript = LanguageMatcher.GetExpectedScript(targetLanguage);
        if (IsNonLatinScript(expectedScript) && ContainsLetters(trimmedOriginal))
        {
            if (!ContainsExpectedScript(trimmedTranslated, expectedScript))
            {
                return OutgoingValidationResult.HardFailure($"MissingExpectedScript:{expectedScript}");
            }
        }

        // 2. Soft check: suspicious verbatim echo of a non-trivial message when target != user's native language
        bool targetMatchesNative = !string.IsNullOrWhiteSpace(userNativeLanguage) &&
                                   LanguageMatcher.IsSameLanguage(targetLanguage, userNativeLanguage);

        if (!targetMatchesNative &&
            trimmedOriginal.Length >= 8 &&
            IncomingTranslationHeuristics.AreMessagesSubstantiallyIdentical(trimmedTranslated, trimmedOriginal))
        {
            return OutgoingValidationResult.SoftFailure("VerbatimEcho");
        }

        // 3. Soft check: English target still carrying non-English diacritics present in the source
        if (LanguageMatcher.IsSameLanguage(targetLanguage, "English") &&
            HasSharedNonEnglishDiacritics(trimmedOriginal, trimmedTranslated))
        {
            return OutgoingValidationResult.SoftFailure("UntranslatedNonEnglishDiacritics");
        }

        return OutgoingValidationResult.Valid();
    }

    private static bool IsNonLatinScript(ExpectedScript script)
    {
        return script is not (ExpectedScript.None or ExpectedScript.Latin);
    }

    private static bool ContainsLetters(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsExpectedScript(string text, ExpectedScript script)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            int cp = rune.Value;
            bool match = script switch
            {
                ExpectedScript.Cjk =>
                    (cp >= 0x4E00 && cp <= 0x9FFF) ||
                    (cp >= 0x3400 && cp <= 0x4DBF) ||
                    (cp >= 0x20000 && cp <= 0x2A6DF),
                ExpectedScript.Japanese =>
                    (cp >= 0x3040 && cp <= 0x309F) || // Hiragana
                    (cp >= 0x30A0 && cp <= 0x30FF) || // Katakana
                    (cp >= 0x4E00 && cp <= 0x9FFF),   // Kanji
                ExpectedScript.Korean =>
                    (cp >= 0xAC00 && cp <= 0xD7AF) || // Hangul Syllables
                    (cp >= 0x1100 && cp <= 0x11FF) || // Hangul Jamo
                    (cp >= 0x3130 && cp <= 0x318F),   // Hangul Compatibility Jamo
                ExpectedScript.Cyrillic =>
                    cp >= 0x0400 && cp <= 0x04FF,
                ExpectedScript.Arabic =>
                    cp >= 0x0600 && cp <= 0x06FF,
                ExpectedScript.Greek =>
                    cp >= 0x0370 && cp <= 0x03FF,
                ExpectedScript.Thai =>
                    cp >= 0x0E00 && cp <= 0x0E7F,
                ExpectedScript.Devanagari =>
                    cp >= 0x0900 && cp <= 0x097F,
                ExpectedScript.Bengali =>
                    cp >= 0x0980 && cp <= 0x09FF,
                ExpectedScript.Hebrew =>
                    cp >= 0x0590 && cp <= 0x05FF,
                _ => true
            };

            if (match)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasSharedNonEnglishDiacritics(string original, string translated)
    {
        foreach (char c in translated)
        {
            if (NonEnglishLatinDiacritics.Contains(c) && original.Contains(c, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

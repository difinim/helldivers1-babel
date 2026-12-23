namespace Babel.Core.Services;

/// <summary>
/// Expected primary writing script for a target language.
/// </summary>
public enum ExpectedScript
{
    None,
    Latin,
    Cjk,
    Japanese,
    Korean,
    Cyrillic,
    Arabic,
    Greek,
    Thai,
    Devanagari,
    Bengali,
    Hebrew
}

/// <summary>
/// Utility for comparing and matching language names, codes, aliases, and dialect variants.
/// </summary>
public static class LanguageMatcher
{
    private static readonly Dictionary<string, string> CanonicalLanguageMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // English
        ["english"] = "en",
        ["inglês"] = "en",
        ["ingles"] = "en",
        ["en"] = "en",

        // Portuguese
        ["portuguese"] = "pt",
        ["português"] = "pt",
        ["portugues"] = "pt",
        ["pt-br"] = "pt",
        ["pt"] = "pt",

        // Spanish
        ["spanish"] = "es",
        ["español"] = "es",
        ["espanol"] = "es",
        ["espanhol"] = "es",
        ["castilian"] = "es",
        ["castellano"] = "es",
        ["es"] = "es",

        // French
        ["french"] = "fr",
        ["français"] = "fr",
        ["francais"] = "fr",
        ["francês"] = "fr",
        ["frances"] = "fr",
        ["fr"] = "fr",

        // German
        ["german"] = "de",
        ["deutsch"] = "de",
        ["alemão"] = "de",
        ["alemao"] = "de",
        ["de"] = "de",

        // Russian
        ["russian"] = "ru",
        ["русский"] = "ru",
        ["russo"] = "ru",
        ["ru"] = "ru",

        // Chinese
        ["chinese"] = "zh",
        ["chinês"] = "zh",
        ["chines"] = "zh",
        ["mandarin"] = "zh",
        ["mandarim"] = "zh",
        ["simplified chinese"] = "zh",
        ["chinese simplified"] = "zh",
        ["traditional chinese"] = "zh",
        ["chinese traditional"] = "zh",
        ["中文"] = "zh",
        ["zh"] = "zh",
        ["zh-cn"] = "zh",
        ["zh-tw"] = "zh",
        ["cn"] = "zh",

        // Japanese
        ["japanese"] = "ja",
        ["japonês"] = "ja",
        ["japones"] = "ja",
        ["nihongo"] = "ja",
        ["日本語"] = "ja",
        ["ja"] = "ja",
        ["jp"] = "ja",

        // Korean
        ["korean"] = "ko",
        ["coreano"] = "ko",
        ["한국어"] = "ko",
        ["ko"] = "ko",
        ["kr"] = "ko",

        // Italian
        ["italian"] = "it",
        ["italiano"] = "it",
        ["it"] = "it",

        // Persian / Farsi
        ["persian"] = "fa",
        ["farsi"] = "fa",
        ["persa"] = "fa",
        ["fa"] = "fa",

        // Tagalog / Filipino
        ["tagalog"] = "tl",
        ["filipino"] = "tl",
        ["tl"] = "tl",
        ["fil"] = "tl",

        // Arabic
        ["arabic"] = "ar",
        ["árabe"] = "ar",
        ["arabe"] = "ar",
        ["ar"] = "ar",

        // Polish
        ["polish"] = "pl",
        ["polski"] = "pl",
        ["polonês"] = "pl",
        ["polones"] = "pl",
        ["pl"] = "pl",

        // Dutch
        ["dutch"] = "nl",
        ["nederlands"] = "nl",
        ["holandês"] = "nl",
        ["holandes"] = "nl",
        ["nl"] = "nl",

        // Turkish
        ["turkish"] = "tr",
        ["türkçe"] = "tr",
        ["turkce"] = "tr",
        ["turco"] = "tr",
        ["tr"] = "tr",

        // Ukrainian
        ["ukrainian"] = "uk",
        ["українська"] = "uk",
        ["ucraniano"] = "uk",
        ["uk"] = "uk",

        // Vietnamese
        ["vietnamese"] = "vi",
        ["tiếng việt"] = "vi",
        ["tieng viet"] = "vi",
        ["vietnamita"] = "vi",
        ["vi"] = "vi",

        // Swedish
        ["swedish"] = "sv",
        ["svenska"] = "sv",
        ["sueco"] = "sv",
        ["sv"] = "sv",

        // Greek
        ["greek"] = "el",
        ["ελληνικά"] = "el",
        ["grego"] = "el",
        ["el"] = "el",

        // Hindi
        ["hindi"] = "hi",
        ["hi"] = "hi",

        // Indonesian
        ["indonesian"] = "id",
        ["bahasa indonesia"] = "id",
        ["indonésio"] = "id",
        ["indonesio"] = "id",
        ["id"] = "id",

        // Malay
        ["malay"] = "ms",
        ["bahasa melayu"] = "ms",
        ["malaio"] = "ms",
        ["ms"] = "ms",

        // Czech
        ["czech"] = "cs",
        ["čeština"] = "cs",
        ["cestina"] = "cs",
        ["tcheco"] = "cs",
        ["cs"] = "cs",

        // Hungarian
        ["hungarian"] = "hu",
        ["magyar"] = "hu",
        ["húngaro"] = "hu",
        ["hungaro"] = "hu",
        ["hu"] = "hu",

        // Romanian
        ["romanian"] = "ro",
        ["română"] = "ro",
        ["romana"] = "ro",
        ["romeno"] = "ro",
        ["ro"] = "ro",

        // Thai
        ["thai"] = "th",
        ["tailandês"] = "th",
        ["tailandes"] = "th",
        ["th"] = "th",

        // Bengali
        ["bengali"] = "bn",
        ["bangla"] = "bn",
        ["bn"] = "bn",

        // Hebrew
        ["hebrew"] = "he",
        ["hebraico"] = "he",
        ["he"] = "he"
    };

    private static readonly Dictionary<string, string> CanonicalOutgoingNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = "English",
        ["pt"] = "Portuguese (PT-BR)",
        ["es"] = "Spanish",
        ["fr"] = "French",
        ["de"] = "German",
        ["ru"] = "Russian",
        ["zh"] = "Simplified Chinese (中文)",
        ["ja"] = "Japanese (日本語)",
        ["ko"] = "Korean (한국어)",
        ["it"] = "Italian",
        ["fa"] = "Persian (Farsi)",
        ["tl"] = "Tagalog (Filipino)",
        ["ar"] = "Arabic",
        ["pl"] = "Polish",
        ["nl"] = "Dutch",
        ["tr"] = "Turkish",
        ["uk"] = "Ukrainian",
        ["vi"] = "Vietnamese",
        ["sv"] = "Swedish",
        ["el"] = "Greek",
        ["hi"] = "Hindi",
        ["id"] = "Indonesian",
        ["ms"] = "Malay",
        ["cs"] = "Czech",
        ["hu"] = "Hungarian",
        ["ro"] = "Romanian",
        ["th"] = "Thai",
        ["bn"] = "Bengali",
        ["he"] = "Hebrew"
    };

    private static readonly Dictionary<string, ExpectedScript> CanonicalScriptMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = ExpectedScript.Latin,
        ["pt"] = ExpectedScript.Latin,
        ["es"] = ExpectedScript.Latin,
        ["fr"] = ExpectedScript.Latin,
        ["de"] = ExpectedScript.Latin,
        ["it"] = ExpectedScript.Latin,
        ["tl"] = ExpectedScript.Latin,
        ["pl"] = ExpectedScript.Latin,
        ["nl"] = ExpectedScript.Latin,
        ["tr"] = ExpectedScript.Latin,
        ["vi"] = ExpectedScript.Latin,
        ["sv"] = ExpectedScript.Latin,
        ["id"] = ExpectedScript.Latin,
        ["ms"] = ExpectedScript.Latin,
        ["cs"] = ExpectedScript.Latin,
        ["hu"] = ExpectedScript.Latin,
        ["ro"] = ExpectedScript.Latin,
        ["zh"] = ExpectedScript.Cjk,
        ["ja"] = ExpectedScript.Japanese,
        ["ko"] = ExpectedScript.Korean,
        ["ru"] = ExpectedScript.Cyrillic,
        ["uk"] = ExpectedScript.Cyrillic,
        ["ar"] = ExpectedScript.Arabic,
        ["fa"] = ExpectedScript.Arabic,
        ["el"] = ExpectedScript.Greek,
        ["th"] = ExpectedScript.Thai,
        ["hi"] = ExpectedScript.Devanagari,
        ["bn"] = ExpectedScript.Bengali,
        ["he"] = ExpectedScript.Hebrew
    };

    /// <summary>
    /// Resolves a user-supplied or detected target language into a clear canonical name for LLM prompts.
    /// Falls back to the trimmed original input if unrecognized.
    /// </summary>
    public static string ResolveOutgoingLanguage(string? targetLanguage)
    {
        if (string.IsNullOrWhiteSpace(targetLanguage))
        {
            return "English";
        }

        string trimmed = targetLanguage.Trim();

        // Preserve explicit Traditional Chinese variant
        if (trimmed.Contains("traditional", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "zh-tw", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "zh_tw", StringComparison.OrdinalIgnoreCase))
        {
            return "Traditional Chinese (繁體中文)";
        }

        string? code = GetCanonicalCode(trimmed);
        if (code != null && CanonicalOutgoingNames.TryGetValue(code, out var canonicalName))
        {
            return canonicalName;
        }

        return trimmed;
    }

    /// <summary>
    /// Returns the canonical ISO-style language code for a language name or alias, or null if unrecognized.
    /// </summary>
    public static string? GetCanonicalCode(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang))
        {
            return null;
        }

        string trimmed = lang.Trim();
        if (CanonicalLanguageMap.TryGetValue(trimmed, out var directCode))
        {
            return directCode;
        }

        foreach (var token in ExtractTokens(trimmed))
        {
            if (CanonicalLanguageMap.TryGetValue(token, out var code))
            {
                return code;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the expected primary writing script for a target language.
    /// </summary>
    public static ExpectedScript GetExpectedScript(string? targetLanguage)
    {
        string? code = GetCanonicalCode(targetLanguage);
        if (code != null && CanonicalScriptMap.TryGetValue(code, out var script))
        {
            return script;
        }

        return ExpectedScript.None;
    }

    /// <summary>
    /// Returns true if the script distinguishes uppercase and lowercase letters.
    /// </summary>
    public static bool UsesCasedScript(ExpectedScript script)
    {
        return script is ExpectedScript.Latin or ExpectedScript.Cyrillic or ExpectedScript.Greek or ExpectedScript.None;
    }

    /// <summary>
    /// Returns true if two language descriptions represent the same language family.
    /// </summary>
    public static bool IsSameLanguage(string? lang1, string? lang2)
    {
        if (string.IsNullOrWhiteSpace(lang1) || string.IsNullOrWhiteSpace(lang2))
        {
            return false;
        }

        lang1 = lang1.Trim();
        lang2 = lang2.Trim();

        if (string.Equals(lang1, "auto", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(lang2, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(lang1, lang2, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var tokens1 = ExtractTokens(lang1);
        var tokens2 = ExtractTokens(lang2);

        // Check direct token match
        foreach (var t1 in tokens1)
        {
            if (tokens2.Contains(t1))
            {
                return true;
            }
        }

        // Check canonical language code mapping
        foreach (var t1 in tokens1)
        {
            if (CanonicalLanguageMap.TryGetValue(t1, out var code1))
            {
                foreach (var t2 in tokens2)
                {
                    if (CanonicalLanguageMap.TryGetValue(t2, out var code2) &&
                        string.Equals(code1, code2, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static HashSet<string> ExtractTokens(string lang)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { lang };

        // Handle parentheses: e.g. "Portuguese (PT-BR)" -> "Portuguese", "PT-BR"
        int openParen = lang.IndexOf('(');
        if (openParen >= 0)
        {
            string basePart = lang[..openParen].Trim();
            if (!string.IsNullOrEmpty(basePart))
            {
                tokens.Add(basePart);
            }

            int closeParen = lang.IndexOf(')', openParen);
            if (closeParen > openParen)
            {
                string insideParen = lang.Substring(openParen + 1, closeParen - openParen - 1).Trim();
                if (!string.IsNullOrEmpty(insideParen))
                {
                    tokens.Add(insideParen);
                }
            }
        }

        // Handle hyphen / underscore: e.g. "pt-br" -> "pt"
        int sepIdx = lang.IndexOfAny(['-', '_']);
        if (sepIdx > 0)
        {
            string prefix = lang[..sepIdx].Trim();
            if (!string.IsNullOrEmpty(prefix))
            {
                tokens.Add(prefix);
            }
        }

        return tokens;
    }
}

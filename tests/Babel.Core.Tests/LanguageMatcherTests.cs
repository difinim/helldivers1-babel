using Babel.Core.Services;

namespace Babel.Core.Tests;

public class LanguageMatcherTests
{
    [Theory]
    [InlineData("English", "English")]
    [InlineData("english", "ENGLISH")]
    [InlineData("Spanish", "spanish")]
    [InlineData("Russian", "Russian")]
    [InlineData("French", "FRENCH")]
    public void IsSameLanguage_ExactOrCaseInsensitive_ReturnsTrue(string lang1, string lang2)
    {
        Assert.True(LanguageMatcher.IsSameLanguage(lang1, lang2));
    }

    [Theory]
    [InlineData("Portuguese (PT-BR)", "Portuguese")]
    [InlineData("Portuguese", "Portuguese (PT-BR)")]
    [InlineData("PT-BR", "Portuguese (PT-BR)")]
    [InlineData("pt-br", "Portuguese")]
    [InlineData("Portuguese (PT-BR)", "Português")]
    [InlineData("Tagalog (Filipino)", "Tagalog")]
    [InlineData("Tagalog (Filipino)", "Filipino")]
    [InlineData("Filipino", "Tagalog (Filipino)")]
    [InlineData("Persian (Farsi)", "Persian")]
    [InlineData("Persian (Farsi)", "Farsi")]
    [InlineData("Farsi", "Persian (Farsi)")]
    public void IsSameLanguage_DialectsAndParentheses_ReturnsTrue(string lang1, string lang2)
    {
        Assert.True(LanguageMatcher.IsSameLanguage(lang1, lang2));
    }

    [Theory]
    [InlineData("en", "English")]
    [InlineData("English", "en")]
    [InlineData("pt", "Portuguese (PT-BR)")]
    [InlineData("es", "Spanish")]
    [InlineData("ru", "Russian")]
    [InlineData("ja", "Japanese")]
    [InlineData("zh", "Chinese")]
    [InlineData("de", "German")]
    [InlineData("fr", "French")]
    public void IsSameLanguage_LanguageCodesAndAliases_ReturnsTrue(string lang1, string lang2)
    {
        Assert.True(LanguageMatcher.IsSameLanguage(lang1, lang2));
    }

    [Theory]
    [InlineData("Russian", "English")]
    [InlineData("Spanish", "Portuguese (PT-BR)")]
    [InlineData("German", "French")]
    [InlineData("Japanese", "Chinese")]
    [InlineData("Italian", "Spanish")]
    [InlineData("Korean", "Japanese")]
    public void IsSameLanguage_DifferentLanguages_ReturnsFalse(string lang1, string lang2)
    {
        Assert.False(LanguageMatcher.IsSameLanguage(lang1, lang2));
    }

    [Theory]
    [InlineData(null, "English")]
    [InlineData("English", null)]
    [InlineData("", "English")]
    [InlineData("   ", "English")]
    [InlineData("auto", "English")]
    [InlineData("English", "auto")]
    [InlineData(null, null)]
    public void IsSameLanguage_NullEmptyOrAuto_ReturnsFalse(string? lang1, string? lang2)
    {
        Assert.False(LanguageMatcher.IsSameLanguage(lang1, lang2));
    }

    [Theory]
    [InlineData("chinese", "Simplified Chinese (中文)")]
    [InlineData("chinês", "Simplified Chinese (中文)")]
    [InlineData("mandarin", "Simplified Chinese (中文)")]
    [InlineData("chinese simplified", "Simplified Chinese (中文)")]
    [InlineData("zh-cn", "Simplified Chinese (中文)")]
    [InlineData("cn", "Simplified Chinese (中文)")]
    [InlineData("zh-tw", "Traditional Chinese (繁體中文)")]
    [InlineData("traditional chinese", "Traditional Chinese (繁體中文)")]
    [InlineData("es", "Spanish")]
    [InlineData("espanhol", "Spanish")]
    [InlineData("inglês", "English")]
    [InlineData("russo", "Russian")]
    [InlineData("japonês", "Japanese (日本語)")]
    [InlineData("coreano", "Korean (한국어)")]
    [InlineData("Klingon", "Klingon")]
    public void ResolveOutgoingLanguage_NormalizesAliasesAndPreservesUnknown(string raw, string expected)
    {
        Assert.Equal(expected, LanguageMatcher.ResolveOutgoingLanguage(raw));
    }

    [Theory]
    [InlineData("chinese", ExpectedScript.Cjk, false)]
    [InlineData("chinês", ExpectedScript.Cjk, false)]
    [InlineData("mandarin", ExpectedScript.Cjk, false)]
    [InlineData("japanese", ExpectedScript.Japanese, false)]
    [InlineData("korean", ExpectedScript.Korean, false)]
    [InlineData("russian", ExpectedScript.Cyrillic, true)]
    [InlineData("thai", ExpectedScript.Thai, false)]
    [InlineData("arabic", ExpectedScript.Arabic, false)]
    [InlineData("english", ExpectedScript.Latin, true)]
    [InlineData("spanish", ExpectedScript.Latin, true)]
    [InlineData("unknown_lang", ExpectedScript.None, true)]
    public void GetExpectedScript_AndUsesCasedScript_ReturnsExpectedValues(
        string language,
        ExpectedScript expectedScript,
        bool expectedCased)
    {
        var script = LanguageMatcher.GetExpectedScript(language);
        Assert.Equal(expectedScript, script);
        Assert.Equal(expectedCased, LanguageMatcher.UsesCasedScript(script));
    }
}

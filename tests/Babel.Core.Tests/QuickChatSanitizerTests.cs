using Babel.Core.Utilities;
using Xunit;

namespace Babel.Core.Tests;

public class QuickChatSanitizerTests
{
    [Fact]
    public void SanitizeInput_NullOrEmpty_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, QuickChatSanitizer.SanitizeInput(null));
        Assert.Equal(string.Empty, QuickChatSanitizer.SanitizeInput(string.Empty));
    }

    [Fact]
    public void SanitizeInput_AsciiRange_Preserved()
    {
        string text = "Moving to objective 123! #$%&*()_+=-~`";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_AllowedWhitespace_Preserved()
    {
        string text = "Line 1\r\nLine 2\tTabbed";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_WesternAccents_Preserved()
    {
        string text = "Olá! Atenção Helldivers: niño, château, Über, Straße, łódź";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_Cyrillic_Preserved()
    {
        string text = "Привет, За демократию!";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_GreekArabicThaiDevanagari_Preserved()
    {
        string greek = "Ελλάδα";
        string arabic = "مرحبا";
        string thai = "สวัสดี";
        string devanagari = "नमस्ते";

        Assert.Equal(greek, QuickChatSanitizer.SanitizeInput(greek));
        Assert.Equal(arabic, QuickChatSanitizer.SanitizeInput(arabic));
        Assert.Equal(thai, QuickChatSanitizer.SanitizeInput(thai));
        Assert.Equal(devanagari, QuickChatSanitizer.SanitizeInput(devanagari));
    }

    [Fact]
    public void SanitizeInput_TextEmoticonsAndKaomoji_Preserved()
    {
        // Text emoticons / kaomoji within U+2000 - U+33FF
        string kaomoji = "(•‿•) ★ → ⚔";
        Assert.Equal(kaomoji, QuickChatSanitizer.SanitizeInput(kaomoji));
    }

    [Fact]
    public void SanitizeInput_Cjk_Preserved()
    {
        string chinese = "民主主义";
        string japanese = "こんにちは";
        string koreanJamo = "ㄱㄴㄷ";

        Assert.Equal(chinese, QuickChatSanitizer.SanitizeInput(chinese));
        Assert.Equal(japanese, QuickChatSanitizer.SanitizeInput(japanese));
        Assert.Equal(koreanJamo, QuickChatSanitizer.SanitizeInput(koreanJamo));
    }

    [Fact]
    public void SanitizeInput_ModernEmojisAndSupplementaryPlane_ReplacedWithQuestionMark()
    {
        string text = "Game on 🎮!";
        Assert.Equal("Game on ?!", QuickChatSanitizer.SanitizeInput(text));

        string multiple = "Danger 💣💥💀 here!";
        Assert.Equal("Danger ??? here!", QuickChatSanitizer.SanitizeInput(multiple));
    }

    [Fact]
    public void SanitizeInput_CharactersOutsideCompatibleRanges_ReplacedWithQuestionMark()
    {
        // U+0280 (Latin letter small capital R in IPA range U+0250-U+036F)
        string ipa = "Test \u0280 test";
        Assert.Equal("Test ? test", QuickChatSanitizer.SanitizeInput(ipa));

        // U+A000 (Yi syllable in range U+A000-U+A48F)
        string yi = "Test \uA000 test";
        Assert.Equal("Test ? test", QuickChatSanitizer.SanitizeInput(yi));

        // U+E000 (Private Use Area)
        string pua = "Test \uE000 test";
        Assert.Equal("Test ? test", QuickChatSanitizer.SanitizeInput(pua));
    }

    [Fact]
    public void SanitizeInput_IsolatedSurrogates_ReplacedWithQuestionMark()
    {
        string textWithHigh = "Test \uD83D test";
        Assert.Equal("Test ? test", QuickChatSanitizer.SanitizeInput(textWithHigh));

        string textWithLow = "Test \uDE00 test";
        Assert.Equal("Test ? test", QuickChatSanitizer.SanitizeInput(textWithLow));
    }

    [Fact]
    public void SanitizeInput_MultilineWithMixedAcceptedAndEmoji_SanitizedAccurately()
    {
        string multiline = "Line 1: Olá! 🎮\r\nLine 2: Привет 💣\nLine 3: 民主主义";
        string expected = "Line 1: Olá! ?\r\nLine 2: Привет ?\nLine 3: 民主主义";
        Assert.Equal(expected, QuickChatSanitizer.SanitizeInput(multiline));
    }
}

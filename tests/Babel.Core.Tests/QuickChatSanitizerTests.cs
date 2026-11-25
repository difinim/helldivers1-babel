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
    public void SanitizeInput_Georgian_Preserved()
    {
        // Georgian (U+10D0 'ა')
        string georgian = "გამარჯობა ა";
        Assert.Equal(georgian, QuickChatSanitizer.SanitizeInput(georgian));
    }

    [Fact]
    public void SanitizeInput_CjkCompatibilityAndFullwidthSymbols_Preserved()
    {
        // CJK compatibility symbols (U+FE30-FE4F '﹏︻︵')
        string cjkCompat = "﹏︻︵";
        Assert.Equal(cjkCompat, QuickChatSanitizer.SanitizeInput(cjkCompat));

        // Fullwidth symbols (U+FF00-FFEF '＾')
        string fullwidth = "＾＿＾";
        Assert.Equal(fullwidth, QuickChatSanitizer.SanitizeInput(fullwidth));
    }

    [Fact]
    public void SanitizeInput_KoreanHangulAndKaomoji_Preserved()
    {
        // Korean Hangul (U+AC00-D7A3)
        string hangul = "안녕하세요";
        Assert.Equal(hangul, QuickChatSanitizer.SanitizeInput(hangul));

        // Text emoticons / Kaomoji
        string kaomoji = "(•‿•) (╯°□°)╯︵ ┻━┻";
        Assert.Equal(kaomoji, QuickChatSanitizer.SanitizeInput(kaomoji));
    }

    [Fact]
    public void SanitizeInput_Cjk_Preserved()
    {
        string chinese = "民主主义";
        string japanese = "こんにちは";

        Assert.Equal(chinese, QuickChatSanitizer.SanitizeInput(chinese));
        Assert.Equal(japanese, QuickChatSanitizer.SanitizeInput(japanese));
    }

    [Fact]
    public void SanitizeInput_ModernEmojis_ReplacedWithQuestionMark()
    {
        string text = "Game on 🎮!";
        Assert.Equal("Game on ?!", QuickChatSanitizer.SanitizeInput(text));

        string multiple = "Danger 💣💥💀 here!";
        Assert.Equal("Danger ??? here!", QuickChatSanitizer.SanitizeInput(multiple));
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
    public void SanitizeInput_MultilineWithMixedBmpAndEmoji_SanitizedAccurately()
    {
        string multiline = "Line 1: Olá! 🎮\r\nLine 2: ა Привет 💣\nLine 3: 안녕하세요 ﹏︻︵ ＾";
        string expected = "Line 1: Olá! ?\r\nLine 2: ა Привет ?\nLine 3: 안녕하세요 ﹏︻︵ ＾";
        Assert.Equal(expected, QuickChatSanitizer.SanitizeInput(multiline));
    }
}

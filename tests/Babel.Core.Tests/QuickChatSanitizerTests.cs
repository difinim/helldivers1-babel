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
    public void SanitizeInput_StandardAscii_ReturnsUnchanged()
    {
        string text = "Moving to objective / Roger that!";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_BmpMultilingualCharacters_ReturnsUnchanged()
    {
        string text = "Olá! Atenção Helldivers: Привет, mundo!";
        Assert.Equal(text, QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_SingleEmoji_ReplacedWithQuestionMark()
    {
        string text = "Game on 🎮!";
        Assert.Equal("Game on ?!", QuickChatSanitizer.SanitizeInput(text));
    }

    [Fact]
    public void SanitizeInput_MultipleEmojis_ReplacedWithQuestionMarks()
    {
        string text = "Danger 💣💥💀 here!";
        Assert.Equal("Danger ??? here!", QuickChatSanitizer.SanitizeInput(text));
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
    public void SanitizeInput_MultilineWithEmojis_ReplacesOnlyEmojis()
    {
        string multiline = "Line 1 🎮\r\nLine 2 💣\nLine 3";
        string expected = "Line 1 ?\r\nLine 2 ?\nLine 3";
        Assert.Equal(expected, QuickChatSanitizer.SanitizeInput(multiline));
    }
}

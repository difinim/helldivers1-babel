using Babel.Core.Models;
using Xunit;

namespace Babel.Core.Tests;

public class InputBindingTests
{
    [Theory]
    [InlineData("MouseLeft", 0u, MouseButtonCode.Left)]
    [InlineData("LMB", 0u, MouseButtonCode.Left)]
    [InlineData("MouseRight", 0u, MouseButtonCode.Right)]
    [InlineData("RMB", 0u, MouseButtonCode.Right)]
    [InlineData("MouseMiddle", 0u, MouseButtonCode.Middle)]
    [InlineData("MMB", 0u, MouseButtonCode.Middle)]
    [InlineData("Mouse4", 0u, MouseButtonCode.XButton1)]
    [InlineData("XButton1", 0u, MouseButtonCode.XButton1)]
    [InlineData("Mouse5", 0u, MouseButtonCode.XButton2)]
    [InlineData("XButton2", 0u, MouseButtonCode.XButton2)]
    [InlineData("Ctrl+Mouse4", (uint)InputBindingHelper.ShortcutModifiers.Control, MouseButtonCode.XButton1)]
    [InlineData("Ctrl+Shift+MouseRight", (uint)(InputBindingHelper.ShortcutModifiers.Control | InputBindingHelper.ShortcutModifiers.Shift), MouseButtonCode.Right)]
    public void TryParseMouseShortcut_ParsesMouseButtonsAndModifiers(string input, uint expectedMods, MouseButtonCode expectedButton)
    {
        bool parsed = InputBindingHelper.TryParseMouseShortcut(input, out uint mods, out MouseButtonCode button);

        Assert.True(parsed);
        Assert.Equal(expectedMods, mods);
        Assert.Equal(expectedButton, button);
    }

    [Theory]
    [InlineData("NumPad5")]
    [InlineData("Ctrl+F10")]
    [InlineData("Space")]
    [InlineData("")]
    public void TryParseMouseShortcut_ReturnsFalseForNonMouseBindings(string input)
    {
        bool parsed = InputBindingHelper.TryParseMouseShortcut(input, out _, out var button);

        Assert.False(parsed);
        Assert.Equal(MouseButtonCode.None, button);
    }

    [Theory]
    [InlineData("NumPad5", "5")]
    [InlineData("MouseLeft", "LMB")]
    [InlineData("MouseRight", "RMB")]
    [InlineData("MouseMiddle", "MMB")]
    [InlineData("Mouse4", "M4")]
    [InlineData("Mouse5", "M5")]
    [InlineData("Ctrl+Mouse4", "Ctrl+M4")]
    [InlineData("Tab", "Tab")]
    [InlineData(null, "5")]
    public void FormatShortLabel_ReturnsCompactOverlayHint(string? input, string expected)
    {
        Assert.Equal(expected, InputBindingHelper.FormatShortLabel(input));
    }

    [Fact]
    public void Config_Defaults_HaveMouseNavigationAndSwallowEnabled()
    {
        var config = new BabelConfig();

        Assert.Equal("NumPad5", config.RadialDialerShortcut);
        Assert.True(config.RadialDialerMouseEnabled);
        Assert.Equal("MouseLeft", config.RadialDialerSelectShortcut);
        Assert.True(config.RadialDialerSwallowInput);
    }
}

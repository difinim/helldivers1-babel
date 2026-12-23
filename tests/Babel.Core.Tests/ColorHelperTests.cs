using System;
using Babel.Core.Models;
using Babel.Core.Utilities;
using Xunit;

namespace Babel.Core.Tests;

public class ColorHelperTests
{
    [Theory]
    [InlineData("#FFC800", "#FFC800")]
    [InlineData("FFC800", "#FFC800")]
    [InlineData("#ffc800", "#FFC800")]
    [InlineData("50a0ff", "#50A0FF")]
    [InlineData("#FFF", "#FFFFFF")]
    [InlineData("f00", "#FF0000")]
    [InlineData("123", "#112233")]
    [InlineData("#abc", "#AABBCC")]
    [InlineData("", "#FFC800")]
    [InlineData(null, "#FFC800")]
    [InlineData("   ", "#FFC800")]
    [InlineData("invalid", "#FFC800")]
    [InlineData("#12345", "#FFC800")]
    [InlineData("#GGGGGG", "#FFC800")]
    public void NormalizeHex_ReturnsValidHexWithHash(string? input, string expected)
    {
        var result = ColorHelper.NormalizeHex(input);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void NormalizeHex_WithCustomDefault_ReturnsCustomDefaultOnInvalid()
    {
        var result = ColorHelper.NormalizeHex("invalid", "#50A0FF");
        Assert.Equal("#50A0FF", result);
    }

    [Fact]
    public void TryParseHex_ValidHexStrings_ParsesRgbCorrectly()
    {
        Assert.True(ColorHelper.TryParseHex("#FFC800", out byte r, out byte g, out byte b));
        Assert.Equal(255, r);
        Assert.Equal(200, g);
        Assert.Equal(0, b);

        Assert.True(ColorHelper.TryParseHex("50A0FF", out r, out g, out b));
        Assert.Equal(0x50, r);
        Assert.Equal(0xA0, g);
        Assert.Equal(0xFF, b);

        Assert.True(ColorHelper.TryParseHex("#FFF", out r, out g, out b));
        Assert.Equal(255, r);
        Assert.Equal(255, g);
        Assert.Equal(255, b);

        Assert.True(ColorHelper.TryParseHex("#000000", out r, out g, out b));
        Assert.Equal(0, r);
        Assert.Equal(0, g);
        Assert.Equal(0, b);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("ZZZZZZ")]
    [InlineData("#1234")]
    [InlineData("#1234567")]
    [InlineData("hello")]
    public void TryParseHex_InvalidInput_ReturnsFalse(string? input)
    {
        Assert.False(ColorHelper.TryParseHex(input, out _, out _, out _));
    }

    [Fact]
    public void RgbToHex_FormatsCorrectly()
    {
        Assert.Equal("#FFC800", ColorHelper.RgbToHex(255, 200, 0));
        Assert.Equal("#000000", ColorHelper.RgbToHex(0, 0, 0));
        Assert.Equal("#FFFFFF", ColorHelper.RgbToHex(255, 255, 255));
        Assert.Equal("#050A0F", ColorHelper.RgbToHex(5, 10, 15));
    }

    [Fact]
    public void RgbToHsv_And_HsvToRgb_RoundTripForPlayerColors()
    {
        foreach (var hex in QuickChatLayer.PlayerColorPalette)
        {
            Assert.True(ColorHelper.TryParseHex(hex, out byte r, out byte g, out byte b));

            ColorHelper.RgbToHsv(r, g, b, out double h, out double s, out double v);
            ColorHelper.HsvToRgb(h, s, v, out byte r2, out byte g2, out byte b2);

            Assert.InRange(Math.Abs(r - r2), 0, 2);
            Assert.InRange(Math.Abs(g - g2), 0, 2);
            Assert.InRange(Math.Abs(b - b2), 0, 2);
        }
    }

    [Theory]
    [InlineData(0, 255, 0, 0)]       // Red
    [InlineData(60, 255, 255, 0)]    // Yellow
    [InlineData(120, 0, 255, 0)]     // Green
    [InlineData(180, 0, 255, 255)]   // Cyan
    [InlineData(240, 0, 0, 255)]     // Blue
    [InlineData(300, 255, 0, 255)]   // Magenta
    public void HsvToRgb_PureHueColors_ConvertAccurately(double hue, byte expectedR, byte expectedG, byte expectedB)
    {
        ColorHelper.HsvToRgb(hue, 1.0, 1.0, out byte r, out byte g, out byte b);
        Assert.Equal(expectedR, r);
        Assert.Equal(expectedG, g);
        Assert.Equal(expectedB, b);
    }

    [Fact]
    public void HsvToRgb_Grayscale_SaturationZero()
    {
        ColorHelper.HsvToRgb(0, 0, 0.5, out byte r, out byte g, out byte b);
        Assert.InRange(r, 127, 128);
        Assert.Equal(r, g);
        Assert.Equal(g, b);

        ColorHelper.HsvToRgb(180, 0, 0.0, out r, out g, out b);
        Assert.Equal(0, r);
        Assert.Equal(0, g);
        Assert.Equal(0, b);

        ColorHelper.HsvToRgb(240, 0, 1.0, out r, out g, out b);
        Assert.Equal(255, r);
        Assert.Equal(255, g);
        Assert.Equal(255, b);
    }

    [Fact]
    public void RgbToHsv_PureColors_CalculatesExpectedHue()
    {
        ColorHelper.RgbToHsv(255, 0, 0, out double hRed, out double sRed, out double vRed);
        Assert.InRange(hRed, 0, 0.1);
        Assert.Equal(1.0, sRed);
        Assert.Equal(1.0, vRed);

        ColorHelper.RgbToHsv(0, 255, 0, out double hGreen, out double sGreen, out double vGreen);
        Assert.InRange(hGreen, 119.9, 120.1);
        Assert.Equal(1.0, sGreen);
        Assert.Equal(1.0, vGreen);

        ColorHelper.RgbToHsv(0, 0, 255, out double hBlue, out double sBlue, out double vBlue);
        Assert.InRange(hBlue, 239.9, 240.1);
        Assert.Equal(1.0, sBlue);
        Assert.Equal(1.0, vBlue);
    }

    [Fact]
    public void HsvToRgb_ClampsNegativeAndOutOfBoundsValues()
    {
        ColorHelper.HsvToRgb(-60, 2.0, 2.0, out byte r, out byte g, out byte b);
        // -60 deg modulo 360 = 300 deg (Magenta)
        Assert.Equal(255, r);
        Assert.Equal(0, g);
        Assert.Equal(255, b);
    }
}

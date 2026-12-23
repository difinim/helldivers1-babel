using System;
using System.Globalization;

namespace Babel.Core.Utilities;

public static class ColorHelper
{
    public const string DefaultColorHex = "#FFC800";

    public static string NormalizeHex(string? hex, string defaultHex = DefaultColorHex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return defaultHex;

        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 3)
        {
            // #RGB -> #RRGGBB
            clean = $"{clean[0]}{clean[0]}{clean[1]}{clean[1]}{clean[2]}{clean[2]}";
        }

        if (clean.Length == 6 && int.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
        {
            return "#" + clean.ToUpperInvariant();
        }

        return defaultHex;
    }

    public static bool TryParseHex(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;

        if (string.IsNullOrWhiteSpace(hex)) return false;

        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 3)
        {
            clean = $"{clean[0]}{clean[0]}{clean[1]}{clean[1]}{clean[2]}{clean[2]}";
        }

        if (clean.Length == 6 &&
            byte.TryParse(clean.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r) &&
            byte.TryParse(clean.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g) &&
            byte.TryParse(clean.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
        {
            return true;
        }

        return false;
    }

    public static string RgbToHex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

    public static void RgbToHsv(byte r, byte g, byte b, out double hue, out double saturation, out double value)
    {
        double rd = r / 255.0;
        double gd = g / 255.0;
        double bd = b / 255.0;

        double max = Math.Max(rd, Math.Max(gd, bd));
        double min = Math.Min(rd, Math.Min(gd, bd));
        double delta = max - min;

        value = max;
        saturation = max <= 0 ? 0 : delta / max;

        if (delta <= 0.00001)
        {
            hue = 0;
        }
        else
        {
            if (Math.Abs(max - rd) < 0.00001)
            {
                hue = (gd - bd) / delta;
                if (hue < 0) hue += 6.0;
            }
            else if (Math.Abs(max - gd) < 0.00001)
            {
                hue = ((bd - rd) / delta) + 2.0;
            }
            else
            {
                hue = ((rd - gd) / delta) + 4.0;
            }

            hue *= 60.0;
            if (hue < 0) hue += 360.0;
            if (hue >= 360.0) hue = 0;
        }
    }

    public static void HsvToRgb(double hue, double saturation, double value, out byte r, out byte g, out byte b)
    {
        hue = (hue % 360 + 360) % 360;
        saturation = Math.Clamp(saturation, 0.0, 1.0);
        value = Math.Clamp(value, 0.0, 1.0);

        if (saturation <= 0.00001)
        {
            byte gray = (byte)Math.Round(value * 255);
            r = gray;
            g = gray;
            b = gray;
            return;
        }

        double hPrime = hue / 60.0;
        int i = (int)Math.Floor(hPrime);
        double f = hPrime - i;

        double p = value * (1.0 - saturation);
        double q = value * (1.0 - (saturation * f));
        double t = value * (1.0 - (saturation * (1.0 - f)));

        double rd, gd, bd;
        switch (i)
        {
            case 0: rd = value; gd = t; bd = p; break;
            case 1: rd = q; gd = value; bd = p; break;
            case 2: rd = p; gd = value; bd = t; break;
            case 3: rd = p; gd = q; bd = value; break;
            case 4: rd = t; gd = p; bd = value; break;
            default: rd = value; gd = p; bd = q; break;
        }

        r = (byte)Math.Clamp((int)Math.Round(rd * 255), 0, 255);
        g = (byte)Math.Clamp((int)Math.Round(gd * 255), 0, 255);
        b = (byte)Math.Clamp((int)Math.Round(bd * 255), 0, 255);
    }
}

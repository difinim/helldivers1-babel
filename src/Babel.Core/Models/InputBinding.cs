using System;

namespace Babel.Core.Models;

public enum MouseButtonCode
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 3,
    XButton1 = 4,
    XButton2 = 5
}

public enum InputBindingKind
{
    None = 0,
    Keyboard = 1,
    Mouse = 2
}

/// <summary>
/// Helpers for parsing and formatting keyboard and mouse button shortcut strings.
/// </summary>
public static class InputBindingHelper
{
    [Flags]
    public enum ShortcutModifiers : uint
    {
        None = 0x0000,
        Alt = 0x0001,
        Control = 0x0002,
        Shift = 0x0004,
        Win = 0x0008
    }

    /// <summary>
    /// Extracts leading modifier prefixes (Ctrl+, Alt+, Shift+, Win+) from a shortcut string
    /// and returns the remaining key or mouse button token.
    /// </summary>
    public static string ExtractModifiers(string shortcut, out uint modifiers)
    {
        modifiers = (uint)ShortcutModifiers.None;
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return string.Empty;
        }

        string remaining = shortcut.Trim();
        bool foundModifier = true;
        while (foundModifier && remaining.Length > 0)
        {
            foundModifier = false;
            if (remaining.StartsWith("Ctrl+", StringComparison.OrdinalIgnoreCase) ||
                remaining.StartsWith("Control+", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= (uint)ShortcutModifiers.Control;
                int idx = remaining.IndexOf('+');
                remaining = remaining[(idx + 1)..].TrimStart();
                foundModifier = true;
            }
            else if (remaining.StartsWith("Alt+", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= (uint)ShortcutModifiers.Alt;
                remaining = remaining[4..].TrimStart();
                foundModifier = true;
            }
            else if (remaining.StartsWith("Shift+", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= (uint)ShortcutModifiers.Shift;
                remaining = remaining[6..].TrimStart();
                foundModifier = true;
            }
            else if (remaining.StartsWith("Win+", StringComparison.OrdinalIgnoreCase) ||
                     remaining.StartsWith("Windows+", StringComparison.OrdinalIgnoreCase))
            {
                modifiers |= (uint)ShortcutModifiers.Win;
                int idx = remaining.IndexOf('+');
                remaining = remaining[(idx + 1)..].TrimStart();
                foundModifier = true;
            }
        }

        return remaining.Trim();
    }

    /// <summary>
    /// Attempts to parse a mouse button token (without modifiers) into a <see cref="MouseButtonCode"/>.
    /// </summary>
    public static bool TryParseMouseButton(string keyPart, out MouseButtonCode button)
    {
        button = MouseButtonCode.None;
        if (string.IsNullOrWhiteSpace(keyPart))
        {
            return false;
        }

        string normalized = keyPart.Trim().ToUpperInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        button = normalized switch
        {
            "MOUSELEFT" or "LMB" or "LEFTCLICK" or "MOUSE1" or "LEFTBUTTON" => MouseButtonCode.Left,
            "MOUSERIGHT" or "RMB" or "RIGHTCLICK" or "MOUSE2" or "RIGHTBUTTON" => MouseButtonCode.Right,
            "MOUSEMIDDLE" or "MMB" or "MIDDLECLICK" or "MOUSE3" or "MIDDLEBUTTON" => MouseButtonCode.Middle,
            "MOUSE4" or "M4" or "XBUTTON1" or "MOUSEX1" or "MOUSEBACK" => MouseButtonCode.XButton1,
            "MOUSE5" or "M5" or "XBUTTON2" or "MOUSEX2" or "MOUSEFORWARD" => MouseButtonCode.XButton2,
            _ => MouseButtonCode.None
        };

        return button != MouseButtonCode.None;
    }

    /// <summary>
    /// Attempts to parse a full shortcut string (optional modifiers + mouse button) into modifiers and a <see cref="MouseButtonCode"/>.
    /// </summary>
    public static bool TryParseMouseShortcut(string shortcut, out uint modifiers, out MouseButtonCode button)
    {
        string keyPart = ExtractModifiers(shortcut, out modifiers);
        return TryParseMouseButton(keyPart, out button);
    }

    /// <summary>
    /// Returns the canonical serialized name for a <see cref="MouseButtonCode"/>.
    /// </summary>
    public static string GetCanonicalMouseButtonName(MouseButtonCode button) => button switch
    {
        MouseButtonCode.Left => "MouseLeft",
        MouseButtonCode.Right => "MouseRight",
        MouseButtonCode.Middle => "MouseMiddle",
        MouseButtonCode.XButton1 => "Mouse4",
        MouseButtonCode.XButton2 => "Mouse5",
        _ => string.Empty
    };

    /// <summary>
    /// Formats a shortcut into a compact badge string for the radial overlay
    /// (e.g., "NumPad5" -> "5", "MouseLeft" -> "LMB", "Ctrl+Mouse4" -> "Ctrl+M4").
    /// </summary>
    public static string FormatShortLabel(string? shortcut, string fallback = "5")
    {
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return fallback;
        }

        string keyPart = ExtractModifiers(shortcut, out uint mods);
        if (string.IsNullOrWhiteSpace(keyPart))
        {
            return shortcut.Trim();
        }

        string shortKey;
        if (TryParseMouseButton(keyPart, out var mouseButton))
        {
            shortKey = mouseButton switch
            {
                MouseButtonCode.Left => "LMB",
                MouseButtonCode.Right => "RMB",
                MouseButtonCode.Middle => "MMB",
                MouseButtonCode.XButton1 => "M4",
                MouseButtonCode.XButton2 => "M5",
                _ => keyPart
            };
        }
        else if (keyPart.StartsWith("NumPad", StringComparison.OrdinalIgnoreCase) && keyPart.Length == 7 && char.IsDigit(keyPart[6]))
        {
            shortKey = keyPart[6..];
        }
        else
        {
            shortKey = keyPart;
        }

        if (mods == 0)
        {
            return shortKey;
        }

        var parts = new System.Collections.Generic.List<string>(5);
        if ((mods & (uint)ShortcutModifiers.Control) != 0) parts.Add("Ctrl");
        if ((mods & (uint)ShortcutModifiers.Shift) != 0) parts.Add("Shift");
        if ((mods & (uint)ShortcutModifiers.Alt) != 0) parts.Add("Alt");
        if ((mods & (uint)ShortcutModifiers.Win) != 0) parts.Add("Win");
        parts.Add(shortKey);
        return string.Join("+", parts);
    }
}

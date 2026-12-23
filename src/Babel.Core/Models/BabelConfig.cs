using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Babel.Core.Services;

namespace Babel.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OverlayPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    Center,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TranslationTone
{
    Casual,
    Normal
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ControllerTriggerCombo
{
    APlusL3,
    APlusR3
}

public class BabelConfig
{
    public string ActiveProvider { get; set; } = "Gemini";
    public string TargetLanguage { get; set; } = "English";
    public string DefaultOutgoingLanguage { get; set; } = "English";
    public TranslationTone TranslationTone { get; set; } = TranslationTone.Casual;
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string TimeFormat { get; set; } = "HH:mm:ss";
    public bool IncomingTranslationEnabled { get; set; } = true;
    public bool OutgoingTranslationEnabled { get; set; } = true;
    public string OutgoingPrefix { get; set; } = ">>";
    public bool DontTranslateStandardOutgoing { get; set; } = true;
    public bool DontTranslateIncomingInTargetLanguage { get; set; } = true;
    public bool LeaveOriginalMessageInChat { get; set; } = false;
    public bool SoundAlertEnabled { get; set; } = true;
    public double TimeoutSeconds { get; set; } = 5.0;
    public string GlobalPauseHotkey { get; set; } = "Ctrl+F10";
    public string ToggleTranslationHotkey { get; set; } = "Ctrl+F11";
    public string ToggleQuickChatHotkey { get; set; } = "Ctrl+F12";
    public string QuickChatOverlayHotkey { get; set; } = "Numpad +";
    public bool ShowToastOverlay { get; set; } = true;
    public bool DebugLoggingEnabled { get; set; } = false;

    private int _overlayScalePercent = 100;
    private bool _percentExplicitlySet;

    /// <summary>
    /// Visual scale percentage for on-screen Toast notifications and Quick Chat Overlay (50% to 200%, step 25%). Default is 100%.
    /// </summary>
    public int OverlayScalePercent
    {
        get => _overlayScalePercent;
        set
        {
            int clamped = Math.Clamp(value, 50, 200);
            _overlayScalePercent = (int)Math.Round(clamped / 25.0) * 25;
            _percentExplicitlySet = true;
        }
    }

    /// <summary>
    /// Calculated scale multiplier based on OverlayScalePercent (50% -> 0.50x, 75% -> 0.75x, 100% -> 1.00x, ..., 200% -> 2.00x).
    /// </summary>
    [JsonIgnore]
    public double OverlayScaleFactor => _overlayScalePercent / 100.0;

    /// <summary>
    /// Legacy scale level (1 to 5) for backward compatibility in C# code.
    /// </summary>
    [JsonIgnore]
    public int OverlayScaleLevel
    {
        get => (_overlayScalePercent - 100) / 25 + 1;
        set => OverlayScalePercent = 100 + (value - 1) * 25;
    }

    /// <summary>
    /// Deserializes legacy OverlayScaleLevel from JSON if OverlayScalePercent was not explicitly provided.
    /// </summary>
    [JsonPropertyName("OverlayScaleLevel")]
    [JsonInclude]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal int? LegacyOverlayScaleLevel
    {
        get => null;
        set
        {
            if (value.HasValue && !_percentExplicitlySet)
            {
                _overlayScalePercent = Math.Clamp(100 + (value.Value - 1) * 25, 50, 200);
            }
        }
    }

    /// <summary>
    /// Target display monitor to show toasts and Quick Chat Overlay on ("Auto", "Primary", or specific display name/id).
    /// </summary>
    public string TargetDisplay { get; set; } = "Auto";

    /// <summary>
    /// Anchor position on screen for Toast notifications. Default is TopRight.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public OverlayPosition ToastPosition { get; set; } = OverlayPosition.TopRight;

    /// <summary>
    /// Anchor position on screen for Quick Chat Overlay. Default is MiddleRight.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public OverlayPosition QuickChatOverlayPosition { get; set; } = OverlayPosition.MiddleRight;

    /// <summary>
    /// Storage limit for persistent chat history table logs in megabytes (0 to 100 MB). Default is 1 MB.
    /// Setting to 0 disables persistent chat logging to disk.
    /// </summary>
    public int ChatHistoryLimitMb { get; set; } = 1;

    // Window geometry & state persistence
    public double? WindowWidth { get; set; } = 1128;
    public double? WindowHeight { get; set; } = 851;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; } = false;

    // Logs column widths persistence (keyed by column header name)
    public Dictionary<string, double> LogColumnWidths { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// DPAPI encrypted Base64 string for Gemini API Key stored securely on disk.
    /// </summary>
    public string GeminiApiKeyEncrypted { get; set; } = string.Empty;

    /// <summary>
    /// DPAPI encrypted Base64 strings for other AI providers stored securely on disk.
    /// </summary>
    public Dictionary<string, string> EncryptedApiKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Plain text runtime property for Gemini API key.
    /// Excluded from JSON serialization to prevent persisting secrets in plain text.
    /// </summary>
    [JsonIgnore]
    public string GeminiApiKey
    {
        get => ApiKeys.GetValueOrDefault("Gemini", string.Empty);
        set => ApiKeys["Gemini"] = value ?? string.Empty;
    }

    /// <summary>
    /// Plain text runtime API keys dictionary for providers.
    /// Excluded from JSON serialization to prevent persisting secrets in plain text.
    /// </summary>
    [JsonIgnore]
    public Dictionary<string, string> ApiKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Gemini"] = "",
        ["OpenAI"] = "",
        ["Claude"] = "",
        ["DeepSeek"] = ""
    };

    /// <summary>
    /// Legacy plain text property used exclusively for backward-compatible deserialization and migration.
    /// Ignored during serialization when null.
    /// </summary>
    [JsonPropertyName("GeminiApiKey")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyGeminiApiKey { get; set; }

    /// <summary>
    /// Legacy plain text dictionary used exclusively for backward-compatible deserialization and migration.
    /// Ignored during serialization when null.
    /// </summary>
    [JsonPropertyName("ApiKeys")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? LegacyApiKeys { get; set; }

    public Dictionary<string, string> ProviderModels { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Gemini"] = "gemini-flash-lite-latest",
        ["OpenAI"] = "gpt-4o-mini",
        ["Claude"] = "claude-3-5-haiku-latest",
        ["DeepSeek"] = "deepseek-chat"
    };

    public List<QuickChatMacro> QuickChatMacros { get; set; } = CreateDefaultMacros();

    /// <summary>
    /// Whether the user has opted in to the radial dialer Layers system instead of classic 10 slots.
    /// </summary>
    public bool QuickChatUseLayers { get; set; } = false;

    /// <summary>
    /// Master toggle/cycle/dismiss shortcut for the radial dialer overlay (default "NumPad5").
    /// Supports both keyboard keys and mouse buttons.
    /// </summary>
    public string RadialDialerShortcut { get; set; } = "NumPad5";

    /// <summary>
    /// Whether mouse movement highlighting and select shortcut are enabled while the radial dialer is open. Default is true.
    /// </summary>
    public bool RadialDialerMouseEnabled { get; set; } = true;

    /// <summary>
    /// Shortcut (keyboard key or mouse button) used to select the currently highlighted slice while the radial dialer is open. Default is "MouseLeft".
    /// </summary>
    public string RadialDialerSelectShortcut { get; set; } = "MouseLeft";

    /// <summary>
    /// Custom shortcuts (keyboard keys or mouse buttons) mapped to each of the 8 radial dialer slices.
    /// Defaults to NumPad1-NumPad4 and NumPad6-NumPad9.
    /// </summary>
    public Dictionary<RadialSliceDirection, string> RadialDialerSliceShortcuts { get; set; } = CreateDefaultRadialSliceShortcuts();

    public static Dictionary<RadialSliceDirection, string> CreateDefaultRadialSliceShortcuts()
    {
        var map = new Dictionary<RadialSliceDirection, string>();
        foreach (RadialSliceDirection dir in Enum.GetValues<RadialSliceDirection>())
        {
            map[dir] = dir.GetDefaultShortcut();
        }
        return map;
    }

    public string GetRadialSliceShortcut(RadialSliceDirection direction)
    {
        if (RadialDialerSliceShortcuts != null &&
            RadialDialerSliceShortcuts.TryGetValue(direction, out var shortcut) &&
            !string.IsNullOrWhiteSpace(shortcut))
        {
            return shortcut;
        }
        return direction.GetDefaultShortcut();
    }

    /// <summary>
    /// Whether to swallow/consume wheel shortcuts (Select and Open/Back/Exit) while the radial dialer is open so they do not trigger in-game actions. Default is true.
    /// </summary>
    public bool RadialDialerSwallowInput { get; set; } = true;

    private int _radialDialerOpacityPercent = 30;

    /// <summary>
    /// Background opacity percentage for the radial dialer overlay (1% to 100%). Default is 30%.
    /// </summary>
    public int RadialDialerOpacityPercent
    {
        get => _radialDialerOpacityPercent;
        set => _radialDialerOpacityPercent = Math.Clamp(value, 1, 100);
    }

    private double _radialDialerAutoDismissSeconds = 1.5;

    /// <summary>
    /// Time window before auto-dismissing the radial dialer overlay after dialing a slice (0.0s to 10.0s). Default is 1.5s.
    /// </summary>
    public double RadialDialerAutoDismissSeconds
    {
        get => _radialDialerAutoDismissSeconds;
        set => _radialDialerAutoDismissSeconds = Math.Clamp(value, 0.0, 10.0);
    }

    /// <summary>
    /// Whether to reset the active layer back to the first layer when the radial dialer overlay is dismissed. Default is true.
    /// </summary>
    public bool RadialDialerResetOnDismiss { get; set; } = true;

    /// <summary>
    /// Whether XInput controller navigation (A + L3 or A + R3 to toggle/back, Right Stick to highlight & release to select) is enabled for the radial dialer. Default is true.
    /// </summary>
    public bool RadialDialerControllerEnabled { get; set; } = true;

    /// <summary>
    /// Controller button combination used to open, navigate back, or close the radial dialer. Default is A + L3.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ControllerTriggerCombo RadialDialerControllerCombo { get; set; } = ControllerTriggerCombo.APlusL3;

    public BabelConfig()
    {
        var defaultPreset = QuickChatPresets.FirstOrDefault(p => p.IsDefault) ?? QuickChatPresets.FirstOrDefault();
        if (defaultPreset != null)
        {
            DefaultPresetId = defaultPreset.Id;
            SelectedPresetId = defaultPreset.Id;
            ActiveDialerPresetId = defaultPreset.Id;
        }
    }

    /// <summary>
    /// Configured quick chat presets for radial dialer.
    /// </summary>
    public List<QuickChatPreset> QuickChatPresets { get; set; } = CreateDefaultPresets();

    /// <summary>
    /// Identifier of the currently selected preset in the desktop editor.
    /// </summary>
    public string SelectedPresetId { get; set; } = string.Empty;

    /// <summary>
    /// Identifier of the preset currently in use by the real in-game radial dialer overlay.
    /// Decoupled from SelectedPresetId (which tracks the preset displayed/edited in the editor).
    /// </summary>
    public string ActiveDialerPresetId { get; set; } = string.Empty;

    /// <summary>
    /// Identifier of the default preset loaded when opening the application.
    /// </summary>
    public string DefaultPresetId { get; set; } = string.Empty;

    public static List<QuickChatPreset> CreateDefaultPresets()
    {
        try
        {
            var assembly = typeof(BabelConfig).Assembly;
            using var stream = assembly.GetManifestResourceStream("Babel.Core.Presets.default_presets.json");
            if (stream != null)
            {
                using var reader = new StreamReader(stream);
                var json = reader.ReadToEnd();
                var presets = JsonSerializer.Deserialize<List<QuickChatPreset>>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (presets != null && presets.Count > 0)
                {
                    foreach (var preset in presets)
                    {
                        preset.Layers ??= CreateDefaultLayers();
                        EnsureRootLayerMigrated(preset.Layers);
                        foreach (var layer in preset.Layers)
                        {
                            layer.EnsureAllSlicesExist();
                        }
                    }
                    return presets;
                }
            }
        }
        catch (Exception ex)
        {
            BabelLog.Warn("BabelConfig", $"Failed to load embedded default presets: {ex.Message}");
        }

        return new List<QuickChatPreset>
        {
            new QuickChatPreset(QuickChatPreset.DefaultPresetName, CreateDefaultLayers()) { IsDefault = true }
        };
    }

    public QuickChatPreset GetDefaultPreset()
    {
        QuickChatPresets ??= new();
        if (QuickChatPresets.Count == 0)
        {
            QuickChatPresets = CreateDefaultPresets();
        }

        var match = QuickChatPresets.FirstOrDefault(p => string.Equals(p.Id, DefaultPresetId, StringComparison.OrdinalIgnoreCase))
                    ?? QuickChatPresets.FirstOrDefault(p => p.IsDefault)
                    ?? QuickChatPresets.FirstOrDefault(p => string.Equals(p.Name, QuickChatPreset.DefaultPresetName, StringComparison.OrdinalIgnoreCase))
                    ?? QuickChatPresets[0];

        DefaultPresetId = match.Id;
        foreach (var p in QuickChatPresets)
        {
            p.IsDefault = (p == match);
        }
        return match;
    }

    public QuickChatPreset GetSelectedPreset()
    {
        QuickChatPresets ??= new();
        if (QuickChatPresets.Count == 0)
        {
            QuickChatPresets = CreateDefaultPresets();
        }

        var selected = QuickChatPresets.FirstOrDefault(p => p.Id == SelectedPresetId);
        if (selected == null)
        {
            selected = QuickChatPresets.FirstOrDefault(p => string.Equals(p.Id, DefaultPresetId, StringComparison.OrdinalIgnoreCase))
                       ?? QuickChatPresets.FirstOrDefault(p => p.IsDefault)
                       ?? QuickChatPresets.FirstOrDefault(p => string.Equals(p.Name, QuickChatPreset.DefaultPresetName, StringComparison.OrdinalIgnoreCase))
                       ?? QuickChatPresets[0];
            SelectedPresetId = selected.Id;
        }
        return selected;
    }

    public QuickChatPreset GetActiveDialerPreset()
    {
        QuickChatPresets ??= new();
        if (QuickChatPresets.Count == 0)
        {
            QuickChatPresets = CreateDefaultPresets();
        }

        var active = QuickChatPresets.FirstOrDefault(p => string.Equals(p.Id, ActiveDialerPresetId, StringComparison.OrdinalIgnoreCase));
        if (active == null)
        {
            active = QuickChatPresets.FirstOrDefault(p => string.Equals(p.Id, SelectedPresetId, StringComparison.OrdinalIgnoreCase))
                     ?? QuickChatPresets.FirstOrDefault(p => string.Equals(p.Id, DefaultPresetId, StringComparison.OrdinalIgnoreCase))
                     ?? QuickChatPresets.FirstOrDefault(p => p.IsDefault)
                     ?? QuickChatPresets.FirstOrDefault(p => string.Equals(p.Name, QuickChatPreset.DefaultPresetName, StringComparison.OrdinalIgnoreCase))
                     ?? QuickChatPresets[0];
            ActiveDialerPresetId = active.Id;
        }
        return active;
    }

    /// <summary>
    /// Configured quick chat layers for the active preset.
    /// </summary>
    public List<QuickChatLayer> QuickChatLayers
    {
        get => GetSelectedPreset().Layers;
        set => GetSelectedPreset().Layers = value ?? CreateDefaultLayers();
    }

    public static List<QuickChatLayer> CreateDefaultLayers()
    {
        return new List<QuickChatLayer>
        {
            QuickChatLayer.CreateRootLayer()
        };
    }

    public QuickChatLayer GetRootLayer()
    {
        return EnsureRootLayerMigrated(QuickChatLayers);
    }

    public static QuickChatLayer EnsureRootLayerMigrated(List<QuickChatLayer> layers)
    {
        var existingRoot = layers.FirstOrDefault(l => l.IsRoot);
        if (existingRoot != null)
        {
            existingRoot.Name = QuickChatLayer.RootLayerName;
            return existingRoot;
        }

        var root = QuickChatLayer.CreateRootLayer();
        var directions = Enum.GetValues<RadialSliceDirection>();

        for (int i = 0; i < directions.Length && i < layers.Count; i++)
        {
            var target = layers[i];
            var slice = root.GetSlice(directions[i]);
            slice.SetLayer(target.Id, target.Name, target.Color);
        }

        layers.Insert(0, root);
        return root;
    }

    /// <summary>
    /// Whether to automatically send a tactical welcome quick chat message when the user is host in a public lobby and a guest player joins.
    /// </summary>
    public bool WelcomeMessageEnabled { get; set; } = true;

    private string _welcomeMessage = "Welcome to the squad! Glad to have you with us.";

    /// <summary>
    /// Tactical welcome quick chat message text, clamped to QuickChatMacro.MaxMessageLength (300 characters).
    /// </summary>
    public string WelcomeMessage
    {
        get => _welcomeMessage;
        set
        {
            var sanitized = Utilities.QuickChatSanitizer.SanitizeInput(value);
            _welcomeMessage = sanitized.Length > QuickChatMacro.MaxMessageLength
                ? sanitized[..QuickChatMacro.MaxMessageLength]
                : sanitized;
        }
    }

    public static List<QuickChatMacro> CreateDefaultMacros()
    {
        return new List<QuickChatMacro>
        {
            new(1, "NumPad1", "Affirmative / Roger that!", true),
            new(2, "NumPad2", "Negative / Cancel that!", true),
            new(3, "NumPad3", "Hold position / Stay here!", true),
            new(4, "NumPad4", "Fall back / Retreat now!", true),
            new(5, "NumPad5", "Need ammo / Resupply here!", true),
            new(6, "NumPad6", "Calling in Reinforcements!", true),
            new(7, "NumPad7", "Watch out! Danger / Heavy enemy!", true),
            new(8, "NumPad8", "Moving to objective!", true),
            new(9, "NumPad9", "Clear the area / Incoming stratagem!", true),
            new(10, "NumPad0", "Thank you, Helldiver!", true)
        };
    }
}

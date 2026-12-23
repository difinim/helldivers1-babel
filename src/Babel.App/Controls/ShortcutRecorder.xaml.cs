using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Babel.Core.Models;

namespace Babel.App.Controls;

public partial class ShortcutRecorder : UserControl
{
    private static int _activeRecorderCount;

    /// <summary>
    /// True while any <see cref="ShortcutRecorder"/> in the app is actively listening for input.
    /// Used by global hooks to avoid triggering or swallowing keys/buttons while recording.
    /// </summary>
    public static bool IsAnyRecorderActive => Volatile.Read(ref _activeRecorderCount) > 0;

    public static readonly DependencyProperty HotkeyProperty =
        DependencyProperty.Register(
            nameof(Hotkey),
            typeof(string),
            typeof(ShortcutRecorder),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHotkeyChanged));

    public static readonly DependencyProperty IsRecordingProperty =
        DependencyProperty.Register(
            nameof(IsRecording),
            typeof(bool),
            typeof(ShortcutRecorder),
            new PropertyMetadata(false, OnIsRecordingChanged));

    public static readonly DependencyProperty AllowMouseButtonsProperty =
        DependencyProperty.Register(
            nameof(AllowMouseButtons),
            typeof(bool),
            typeof(ShortcutRecorder),
            new PropertyMetadata(false, OnAllowMouseButtonsChanged));

    public event EventHandler<string>? HotkeyChanged;

    public string Hotkey
    {
        get => (string)GetValue(HotkeyProperty);
        set => SetValue(HotkeyProperty, value);
    }

    public bool IsRecording
    {
        get => (bool)GetValue(IsRecordingProperty);
        private set => SetValue(IsRecordingProperty, value);
    }

    public bool AllowMouseButtons
    {
        get => (bool)GetValue(AllowMouseButtonsProperty);
        set => SetValue(AllowMouseButtonsProperty, value);
    }

    public ShortcutRecorder()
    {
        InitializeComponent();
        UpdateNormalText();
        UpdateTooltip();
        Unloaded += (_, _) => CancelRecording();
    }

    private static void OnAllowMouseButtonsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ShortcutRecorder control)
        {
            control.UpdateTooltip();
            if (control.IsRecording)
            {
                control.UpdateRecordingText();
            }
        }
    }

    private void UpdateTooltip()
    {
        RecordButton.ToolTip = AllowMouseButtons
            ? "Click to record keyboard or mouse button shortcut (Escape to cancel)"
            : "Click to record hotkey shortcut (Escape to cancel)";
    }

    private static void OnHotkeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ShortcutRecorder control && !control.IsRecording)
        {
            control.UpdateNormalText();
        }
    }

    private static void OnIsRecordingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ShortcutRecorder control)
        {
            if ((bool)e.NewValue)
            {
                control.UpdateRecordingText();
            }
            else
            {
                control.UpdateNormalText();
            }
        }
    }

    private void UpdateNormalText()
    {
        if (string.IsNullOrWhiteSpace(Hotkey))
        {
            RecordButton.Content = AllowMouseButtons ? "[ Press Key / Mouse... ]" : "[ Press Key... ]";
        }
        else
        {
            var trimmed = Hotkey.Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                RecordButton.Content = trimmed;
            }
            else
            {
                RecordButton.Content = $"[ {trimmed} ]";
            }
        }
    }

    private void UpdateRecordingText()
    {
        var mods = GetActiveModifiers();
        if (mods.Count == 0)
        {
            RecordButton.Content = AllowMouseButtons ? "[ Press Key / Mouse... ]" : "[ Press Keys... ]";
        }
        else
        {
            RecordButton.Content = $"[ {string.Join("+", mods)} + ... ]";
        }
    }

    private void OnRecordButtonClicked(object sender, RoutedEventArgs e)
    {
        if (!IsRecording)
        {
            StartRecording();
        }
        else
        {
            CancelRecording();
        }
    }

    private Window? _hookedWindow;
    private bool _countedAsActive;
    private MouseButton? _suppressNextMouseUpButton;

    public void StartRecording()
    {
        if (IsRecording) return;

        IsRecording = true;
        if (!_countedAsActive)
        {
            Interlocked.Increment(ref _activeRecorderCount);
            _countedAsActive = true;
        }

        _hookedWindow = Window.GetWindow(this);
        if (_hookedWindow != null)
        {
            _hookedWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
            _hookedWindow.PreviewKeyUp += OnWindowPreviewKeyUp;
            if (AllowMouseButtons)
            {
                _hookedWindow.PreviewMouseDown += OnWindowPreviewMouseDown;
                _hookedWindow.PreviewMouseUp += OnWindowPreviewMouseUp;
            }
        }

        RecordButton.Focus();
        Keyboard.Focus(RecordButton);
        UpdateRecordingText();
    }

    public void CancelRecording()
    {
        _suppressNextMouseUpButton = null;
        DetachWindowHooks();
        ReleaseActiveCount();
        IsRecording = false;
        UpdateNormalText();
    }

    private void StopRecording()
    {
        DetachWindowHooks();
        ReleaseActiveCount();
        IsRecording = false;
        UpdateNormalText();
    }

    private void ReleaseActiveCount()
    {
        if (_countedAsActive)
        {
            Interlocked.Decrement(ref _activeRecorderCount);
            _countedAsActive = false;
        }
    }

    private void DetachWindowHooks()
    {
        if (_hookedWindow != null)
        {
            _hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
            _hookedWindow.PreviewKeyUp -= OnWindowPreviewKeyUp;
            _hookedWindow.PreviewMouseDown -= OnWindowPreviewMouseDown;
            if (_suppressNextMouseUpButton == null)
            {
                _hookedWindow.PreviewMouseUp -= OnWindowPreviewMouseUp;
                _hookedWindow = null;
            }
        }
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!IsRecording || !AllowMouseButtons) return;

        MouseButtonCode buttonCode = e.ChangedButton switch
        {
            MouseButton.Left => MouseButtonCode.Left,
            MouseButton.Right => MouseButtonCode.Right,
            MouseButton.Middle => MouseButtonCode.Middle,
            MouseButton.XButton1 => MouseButtonCode.XButton1,
            MouseButton.XButton2 => MouseButtonCode.XButton2,
            _ => MouseButtonCode.None
        };

        if (buttonCode == MouseButtonCode.None) return;

        e.Handled = true;
        _suppressNextMouseUpButton = e.ChangedButton;

        string canonicalButton = InputBindingHelper.GetCanonicalMouseButtonName(buttonCode);
        var mods = GetActiveModifiers();
        string canonicalShortcut = mods.Count > 0
            ? $"{string.Join("+", mods)}+{canonicalButton}"
            : canonicalButton;

        Hotkey = canonicalShortcut;
        HotkeyChanged?.Invoke(this, canonicalShortcut);

        StopRecording();
    }

    private void OnWindowPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_suppressNextMouseUpButton == e.ChangedButton)
        {
            e.Handled = true;
            _suppressNextMouseUpButton = null;
            if (!IsRecording && _hookedWindow != null)
            {
                _hookedWindow.PreviewMouseUp -= OnWindowPreviewMouseUp;
                _hookedWindow = null;
            }
        }
        else if (IsRecording && AllowMouseButtons)
        {
            e.Handled = true;
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        HandleKeyEvent(e);
    }

    private void OnWindowPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!IsRecording) return;
        e.Handled = true;
        UpdateRecordingText();
    }

    private void OnRecordButtonPreviewKeyDown(object sender, KeyEventArgs e)
    {
        HandleKeyEvent(e);
    }

    private void OnRecordButtonPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!IsRecording) return;
        e.Handled = true;
        UpdateRecordingText();
    }

    private void HandleKeyEvent(KeyEventArgs e)
    {
        if (!IsRecording) return;

        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.ImeProcessed)
        {
            key = e.ImeProcessedKey;
        }

        // If user presses Escape, cancel recording without changing existing shortcut
        if (key == Key.Escape)
        {
            CancelRecording();
            return;
        }

        // If user presses a modifier key alone, keep listening and show "[ Ctrl + ... ]"
        if (IsModifierKey(key))
        {
            UpdateRecordingText();
            return;
        }

        // Non-modifier key was pressed! Formats canonical key string
        string canonicalKey = FormatKey(key);
        if (string.IsNullOrEmpty(canonicalKey))
        {
            return;
        }

        var mods = GetActiveModifiers();
        string canonicalShortcut = mods.Count > 0
            ? $"{string.Join("+", mods)}+{canonicalKey}"
            : canonicalKey;

        // Commits the shortcut to the target property
        Hotkey = canonicalShortcut;
        HotkeyChanged?.Invoke(this, canonicalShortcut);

        // Exits listening mode, restores normal button appearance
        StopRecording();
    }

    private static bool IsModifierKey(Key key)
    {
        return key switch
        {
            Key.LeftCtrl or Key.RightCtrl or
            Key.LeftShift or Key.RightShift or
            Key.LeftAlt or Key.RightAlt or
            Key.LWin or Key.RWin => true,
            _ => false
        };
    }

    private static List<string> GetActiveModifiers()
    {
        var list = new List<string>(4);

        bool ctrl = Keyboard.IsKeyDown(Key.LeftCtrl) ||
                    Keyboard.IsKeyDown(Key.RightCtrl) ||
                    (Keyboard.Modifiers & ModifierKeys.Control) != 0;

        bool shift = Keyboard.IsKeyDown(Key.LeftShift) ||
                     Keyboard.IsKeyDown(Key.RightShift) ||
                     (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        bool alt = Keyboard.IsKeyDown(Key.LeftAlt) ||
                   Keyboard.IsKeyDown(Key.RightAlt) ||
                   (Keyboard.Modifiers & ModifierKeys.Alt) != 0;

        bool win = Keyboard.IsKeyDown(Key.LWin) ||
                   Keyboard.IsKeyDown(Key.RWin) ||
                   (Keyboard.Modifiers & ModifierKeys.Windows) != 0;

        if (ctrl) list.Add("Ctrl");
        if (shift) list.Add("Shift");
        if (alt) list.Add("Alt");
        if (win) list.Add("Win");

        return list;
    }

    private static string FormatKey(Key key)
    {
        // 1. Direct NumPad keys (standard NumLock ON key codes)
        if (key >= Key.NumPad0 && key <= Key.NumPad9)
        {
            return $"NumPad{(int)key - (int)Key.NumPad0}";
        }

        // 2. NumPad keys when NumLock is OFF (Windows sends navigation virtual keys)
        if (!Keyboard.IsKeyToggled(Key.NumLock))
        {
            switch (key)
            {
                case Key.Insert: return "NumPad0";
                case Key.End: return "NumPad1";
                case Key.Down: return "NumPad2";
                case Key.PageDown: return "NumPad3";
                case Key.Left: return "NumPad4";
                case Key.Clear: return "NumPad5";
                case Key.Right: return "NumPad6";
                case Key.Home: return "NumPad7";
                case Key.Up: return "NumPad8";
                case Key.PageUp: return "NumPad9";
            }
        }

        return key switch
        {
            Key.Return or Key.Enter => "Enter",
            Key.Space => "Space",
            Key.Tab => "Tab",
            Key.Back => "Back",
            Key.Delete => "Delete",
            Key.Insert => "Insert",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.Left => "Left",
            Key.Right => "Right",

            Key.Add => "Numpad +",
            Key.Subtract => "Numpad -",
            Key.Multiply => "Numpad *",
            Key.Divide => "Numpad /",
            Key.Decimal => "Numpad .",

            Key.D0 => "0",
            Key.D1 => "1",
            Key.D2 => "2",
            Key.D3 => "3",
            Key.D4 => "4",
            Key.D5 => "5",
            Key.D6 => "6",
            Key.D7 => "7",
            Key.D8 => "8",
            Key.D9 => "9",

            >= Key.A and <= Key.Z => key.ToString(),
            >= Key.F1 and <= Key.F24 => key.ToString(),

            _ => key.ToString()
        };
    }
}

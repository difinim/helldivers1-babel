using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Babel.App.Controls;
using Babel.Core.Models;
using Babel.Core.Services;

namespace Babel.App.Views;

public partial class DialerSliceShortcutsDialog : Window
{
    private static readonly Brush DefaultBorderBrush = new SolidColorBrush(Color.FromRgb(0x2D, 0x32, 0x3F));
    private static readonly Brush ConflictBorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0x6C, 0x75));
    private static readonly Brush WarningBorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00));

    private static readonly Brush ErrorBannerBg = new SolidColorBrush(Color.FromRgb(0x24, 0x18, 0x1C));
    private static readonly Brush ErrorBannerFg = new SolidColorBrush(Color.FromRgb(0xE0, 0x6C, 0x75));
    private static readonly Brush WarningBannerBg = new SolidColorBrush(Color.FromRgb(0x26, 0x22, 0x14));
    private static readonly Brush WarningBannerFg = new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00));

    private readonly Dictionary<RadialSliceDirection, (Border Cell, ShortcutRecorder Recorder)> _controls;
    private readonly string _openBackShortcut;

    public Dictionary<RadialSliceDirection, string> SliceShortcuts { get; } = new();

    public DialerSliceShortcutsDialog(
        IReadOnlyDictionary<RadialSliceDirection, string>? currentShortcuts,
        string? openBackShortcut = null)
    {
        InitializeComponent();

        _openBackShortcut = openBackShortcut?.Trim() ?? string.Empty;
        CenterShortcutBadge.Text = $"[ {InputBindingHelper.FormatShortLabel(_openBackShortcut)} ]";

        _controls = new Dictionary<RadialSliceDirection, (Border, ShortcutRecorder)>
        {
            [RadialSliceDirection.NorthWest] = (CellNorthWest, RecorderNorthWest),
            [RadialSliceDirection.North] = (CellNorth, RecorderNorth),
            [RadialSliceDirection.NorthEast] = (CellNorthEast, RecorderNorthEast),
            [RadialSliceDirection.West] = (CellWest, RecorderWest),
            [RadialSliceDirection.East] = (CellEast, RecorderEast),
            [RadialSliceDirection.SouthWest] = (CellSouthWest, RecorderSouthWest),
            [RadialSliceDirection.South] = (CellSouth, RecorderSouth),
            [RadialSliceDirection.SouthEast] = (CellSouthEast, RecorderSouthEast)
        };

        foreach (var (dir, (_, recorder)) in _controls)
        {
            string value = currentShortcuts != null &&
                           currentShortcuts.TryGetValue(dir, out var configured) &&
                           !string.IsNullOrWhiteSpace(configured)
                ? configured
                : dir.GetDefaultShortcut();

            recorder.Hotkey = value;
            SliceShortcuts[dir] = value;
        }

        ValidateShortcuts();
    }

    private void OnSliceShortcutChanged(object? sender, string newHotkey)
    {
        ValidateShortcuts();
    }

    private void ValidateShortcuts()
    {
        var normalizedMap = new Dictionary<string, List<RadialSliceDirection>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (dir, (cell, recorder)) in _controls)
        {
            cell.BorderBrush = DefaultBorderBrush;
            cell.BorderThickness = new Thickness(1);

            string key = (recorder.Hotkey ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(key)) continue;

            if (!normalizedMap.TryGetValue(key, out var list))
            {
                list = new List<RadialSliceDirection>();
                normalizedMap[key] = list;
            }
            list.Add(dir);
        }

        var duplicateDirections = new HashSet<RadialSliceDirection>();
        foreach (var kvp in normalizedMap)
        {
            if (kvp.Value.Count > 1)
            {
                foreach (var dir in kvp.Value)
                {
                    duplicateDirections.Add(dir);
                }
            }
        }

        if (duplicateDirections.Count > 0)
        {
            foreach (var dir in duplicateDirections)
            {
                var cell = _controls[dir].Cell;
                cell.BorderBrush = ConflictBorderBrush;
                cell.BorderThickness = new Thickness(1.5);
            }

            StatusBanner.Background = ErrorBannerBg;
            StatusBanner.BorderBrush = ConflictBorderBrush;
            StatusBannerText.Foreground = ErrorBannerFg;
            StatusBannerText.Text = LocalizationService.Instance.GetString("SliceShortcuts_DuplicateError");
            StatusBanner.Visibility = Visibility.Visible;
            ConfirmButton.IsEnabled = false;
            return;
        }

        ConfirmButton.IsEnabled = true;

        // Non-blocking warning if any slice matches the Open/Back shortcut
        if (!string.IsNullOrWhiteSpace(_openBackShortcut) &&
            normalizedMap.TryGetValue(_openBackShortcut, out var openBackConflicts) &&
            openBackConflicts.Count > 0)
        {
            foreach (var dir in openBackConflicts)
            {
                var cell = _controls[dir].Cell;
                cell.BorderBrush = WarningBorderBrush;
                cell.BorderThickness = new Thickness(1.5);
            }

            StatusBanner.Background = WarningBannerBg;
            StatusBanner.BorderBrush = WarningBorderBrush;
            StatusBannerText.Foreground = WarningBannerFg;
            StatusBannerText.Text = LocalizationService.Instance.Format(
                "SliceShortcuts_OpenBackConflictWarning",
                InputBindingHelper.FormatShortLabel(_openBackShortcut));
            StatusBanner.Visibility = Visibility.Visible;
            return;
        }

        StatusBanner.Visibility = Visibility.Collapsed;
    }

    private void OnResetDefaultsClicked(object sender, RoutedEventArgs e)
    {
        foreach (var (dir, (_, recorder)) in _controls)
        {
            recorder.CancelRecording();
            recorder.Hotkey = dir.GetDefaultShortcut();
        }
        ValidateShortcuts();
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        ValidateShortcuts();
        if (!ConfirmButton.IsEnabled) return;

        SliceShortcuts.Clear();
        foreach (var (dir, (_, recorder)) in _controls)
        {
            string val = string.IsNullOrWhiteSpace(recorder.Hotkey)
                ? dir.GetDefaultShortcut()
                : recorder.Hotkey.Trim();
            SliceShortcuts[dir] = val;
        }

        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        foreach (var (_, (_, recorder)) in _controls)
        {
            recorder.CancelRecording();
        }
        DialogResult = false;
        Close();
    }
}

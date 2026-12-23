using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Babel.Core.Models;
using Babel.Core.Services;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public partial class SliceEditDialog : Window
{
    private readonly RadialSlice _slice;
    private readonly QuickChatLayer _currentLayer;
    private readonly List<QuickChatLayer> _availableLayers;
    private string _selectedColorHex;

    public RadialSlotType ResultSlotType { get; private set; } = RadialSlotType.Empty;
    public string SliceName { get; private set; } = string.Empty;
    public string MessageText { get; private set; } = string.Empty;
    public bool DoNotTranslate { get; private set; }
    public string? TargetLayerId { get; private set; }
    public string? TargetLayerName { get; private set; }
    public string? TargetLayerColor { get; private set; }
    public QuickChatLayer? NewlyCreatedLayer { get; private set; }
    public bool RequestNavigateIntoLayer { get; private set; }

    public SliceEditDialog(
        RadialSlice slice,
        int currentDepth,
        QuickChatLayer currentLayer,
        IEnumerable<QuickChatLayer> allLayers,
        IEnumerable<string>? ancestorIds = null,
        string? configuredShortcut = null)
    {
        InitializeComponent();

        _slice = slice;
        _currentLayer = currentLayer;

        string dirCode = slice.Direction.GetDirectionCode();
        Title = string.Format(LocalizationService.Instance.GetString("SliceEdit_Title"), dirCode);

        DirectionCodeBadge.Text = dirCode;
        string displayShortcut = !string.IsNullOrWhiteSpace(configuredShortcut) ? configuredShortcut : slice.Shortcut;
        DirectionNameText.Text = $"{slice.Direction} — {displayShortcut}";

        // Pick a default color from player's palette different from current layer
        _selectedColorHex = QuickChatLayer.GetRandomPaletteColor(currentLayer.Color);
        HighlightSelectedPaletteButton(_selectedColorHex);

        // Filter available layers: exclude Root, self, and any ancestor or cyclic path
        var ancestorSet = ancestorIds != null ? new HashSet<string>(ancestorIds, StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ancestorSet.Add(currentLayer.Id);

        var layerMap = allLayers
            .GroupBy(l => l.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        _availableLayers = allLayers
            .Where(l => !l.IsRoot && !ancestorSet.Contains(l.Id) && !CanReachAnyAncestor(l, ancestorSet, layerMap))
            .ToList();

        ExistingLayerComboBox.ItemsSource = _availableLayers;
        ExistingLayerComboBox.SelectionChanged += (s, e) => UpdateOpenInEditorButtonVisibility();

        if (_availableLayers.Count == 0)
        {
            NoLayersText.Visibility = Visibility.Visible;
            SelectExistingRadio.IsEnabled = false;
            CreateNewRadio.IsChecked = true;
        }
        else
        {
            ExistingLayerComboBox.SelectedIndex = 0;
            SelectExistingRadio.IsChecked = true;
        }

        if (slice.SlotType == RadialSlotType.Layer)
        {
            LayerRadio.IsChecked = true;
            if (!string.IsNullOrWhiteSpace(slice.TargetLayerId))
            {
                var match = _availableLayers.FirstOrDefault(l => l.Id == slice.TargetLayerId);
                if (match != null)
                {
                    ExistingLayerComboBox.SelectedItem = match;
                    SelectExistingRadio.IsChecked = true;
                }
                OpenInEditorBtn.Visibility = Visibility.Visible;
            }
        }
        else
        {
            MessageRadio.IsChecked = true;
        }

        SliceNameTextBox.Text = slice.SliceName;
        MessageTextBox.Text = slice.MessageText;
        DoNotTranslateCheckBox.IsChecked = slice.DoNotTranslate;
        UpdateCharCount();
        UpdateViewVisibility();
    }

    private void OnSlotTypeChanged(object sender, RoutedEventArgs e)
    {
        UpdateViewVisibility();
    }

    private void OnLayerChoiceModeChanged(object? sender, RoutedEventArgs? e)
    {
        if (ExistingLayerComboBox != null)
        {
            ExistingLayerComboBox.IsEnabled = SelectExistingRadio?.IsChecked == true && _availableLayers.Count > 0;
        }
        if (NewLayerNameTextBox != null)
        {
            bool isNew = CreateNewRadio?.IsChecked == true;
            NewLayerNameTextBox.IsEnabled = isNew;
            if (PalettePanel != null) PalettePanel.IsEnabled = isNew;
        }
        UpdateOpenInEditorButtonVisibility();
    }

    private void UpdateViewVisibility()
    {
        if (MessagePanel == null || LayerPanel == null) return;

        bool isMessage = MessageRadio.IsChecked == true;
        MessagePanel.Visibility = isMessage ? Visibility.Visible : Visibility.Collapsed;
        LayerPanel.Visibility = isMessage ? Visibility.Collapsed : Visibility.Visible;

        if (!isMessage)
        {
            OnLayerChoiceModeChanged(null, null);
        }
        UpdateOpenInEditorButtonVisibility();
    }

    private void UpdateOpenInEditorButtonVisibility()
    {
        if (OpenInEditorBtn == null) return;

        bool isLayer = LayerRadio?.IsChecked == true;
        bool hasTarget = false;

        if (isLayer)
        {
            if (SelectExistingRadio?.IsChecked == true && ExistingLayerComboBox?.SelectedItem is QuickChatLayer)
            {
                hasTarget = true;
            }
            else if (_slice.SlotType == RadialSlotType.Layer && !string.IsNullOrWhiteSpace(_slice.TargetLayerId))
            {
                hasTarget = true;
            }
        }

        OpenInEditorBtn.Visibility = hasTarget ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPaletteColorClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string hex)
        {
            _selectedColorHex = hex;
            HighlightSelectedPaletteButton(hex);
        }
    }

    private void HighlightSelectedPaletteButton(string hex)
    {
        var buttons = new[] { ColorBtnP1, ColorBtnP2, ColorBtnP3, ColorBtnP4 };
        foreach (var b in buttons)
        {
            if (b == null) continue;
            bool isMatch = string.Equals(b.Tag as string, hex, StringComparison.OrdinalIgnoreCase);
            b.BorderThickness = new Thickness(isMatch ? 2.5 : 0.8);
            b.BorderBrush = isMatch ? new SolidColorBrush(Colors.White) : new SolidColorBrush(Color.FromArgb(100, 0, 0, 0));
        }
    }

    private void OnMessageTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            string current = textBox.Text;
            string sanitized = QuickChatSanitizer.SanitizeInput(current);
            if (sanitized != current)
            {
                int caret = textBox.CaretIndex;
                int diff = current.Length - sanitized.Length;
                textBox.Text = sanitized;
                textBox.CaretIndex = Math.Clamp(caret - diff, 0, sanitized.Length);
            }
        }
        UpdateCharCount();
    }

    private void UpdateCharCount()
    {
        int count = MessageTextBox.Text?.Length ?? 0;
        CharCountText.Text = $"{count}/300";

        if (count >= 300)
        {
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x6C, 0x75));
        }
        else if (count >= 250)
        {
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00));
        }
        else
        {
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0x73, 0x79, 0x88));
        }
    }

    private void OnOpenLayerInEditorClicked(object sender, RoutedEventArgs e)
    {
        if (!CommitChanges()) return;

        if (string.IsNullOrWhiteSpace(TargetLayerId))
        {
            return;
        }

        RequestNavigateIntoLayer = true;
        DialogResult = true;
        Close();
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        ResultSlotType = RadialSlotType.Empty;
        SliceName = string.Empty;
        MessageText = string.Empty;
        DoNotTranslate = false;
        TargetLayerId = null;
        TargetLayerName = null;
        TargetLayerColor = null;
        NewlyCreatedLayer = null;

        DialogResult = true;
        Close();
    }

    private bool CommitChanges()
    {
        if (MessageRadio.IsChecked == true)
        {
            SliceName = SliceNameTextBox.Text?.Trim() ?? string.Empty;
            MessageText = MessageTextBox.Text?.TrimEnd() ?? string.Empty;
            DoNotTranslate = DoNotTranslateCheckBox.IsChecked == true;

            if (string.IsNullOrWhiteSpace(MessageText) && string.IsNullOrWhiteSpace(SliceName))
            {
                ResultSlotType = RadialSlotType.Empty;
            }
            else
            {
                ResultSlotType = RadialSlotType.Message;
            }

            TargetLayerId = null;
            TargetLayerName = null;
            TargetLayerColor = null;
            NewlyCreatedLayer = null;
            return true;
        }
        else
        {
            ResultSlotType = RadialSlotType.Layer;
            SliceName = string.Empty;
            MessageText = string.Empty;

            if (SelectExistingRadio.IsChecked == true)
            {
                if (ExistingLayerComboBox.SelectedItem is QuickChatLayer existing)
                {
                    TargetLayerId = existing.Id;
                    TargetLayerName = existing.Name;
                    TargetLayerColor = existing.Color;
                    NewlyCreatedLayer = null;
                    return true;
                }
                else if (!string.IsNullOrWhiteSpace(_slice.TargetLayerId))
                {
                    TargetLayerId = _slice.TargetLayerId;
                    TargetLayerName = _slice.TargetLayerName;
                    TargetLayerColor = _slice.TargetLayerColor;
                    NewlyCreatedLayer = null;
                    return true;
                }
                else
                {
                    MessageBox.Show(this, "Please select an existing layer or choose to create a new layer.", "Babel", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }
            else
            {
                string name = NewLayerNameTextBox.Text?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = "Layer";
                }

                var newLayer = new QuickChatLayer(name, _selectedColorHex);
                NewlyCreatedLayer = newLayer;
                TargetLayerId = newLayer.Id;
                TargetLayerName = newLayer.Name;
                TargetLayerColor = newLayer.Color;
                return true;
            }
        }
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        if (!CommitChanges()) return;

        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static bool CanReachAnyAncestor(QuickChatLayer candidate, HashSet<string> ancestorSet, Dictionary<string, QuickChatLayer> layerMap)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { candidate.Id };
        var queue = new Queue<QuickChatLayer>();
        queue.Enqueue(candidate);

        while (queue.Count > 0)
        {
            var curr = queue.Dequeue();
            foreach (var s in curr.Slices)
            {
                if (s.SlotType == RadialSlotType.Layer && !string.IsNullOrWhiteSpace(s.TargetLayerId))
                {
                    if (ancestorSet.Contains(s.TargetLayerId))
                    {
                        return true;
                    }
                    if (visited.Add(s.TargetLayerId) && layerMap.TryGetValue(s.TargetLayerId, out var nextLayer))
                    {
                        queue.Enqueue(nextLayer);
                    }
                }
            }
        }

        return false;
    }
}

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Babel.Core.Services;

namespace Babel.App.Views;

public partial class LayerEditDialog : Window
{
    public string LayerName { get; private set; } = string.Empty;
    public string LayerColor { get; private set; } = "#FFC800";

    public LayerEditDialog(string initialName, string initialColor, bool isNew = false)
    {
        InitializeComponent();

        Title = LocalizationService.Instance.GetString(isNew ? "LayerEdit_Title_Add" : "LayerEdit_Title_Edit");
        LayerName = initialName;
        LayerColor = string.IsNullOrWhiteSpace(initialColor) ? "#FFC800" : initialColor;

        LayerNameTextBox.Text = LayerName;
        ColorHexTextBox.Text = LayerColor;
        UpdateColorPreview(LayerColor);
    }

    private void OnSwatchClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Background is SolidColorBrush brush)
        {
            var hex = $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}";
            ColorHexTextBox.Text = hex;
        }
    }

    private void OnColorHexChanged(object sender, TextChangedEventArgs e)
    {
        UpdateColorPreview(ColorHexTextBox.Text);
    }

    private void UpdateColorPreview(string hex)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                if (!hex.StartsWith('#')) hex = "#" + hex;
                var color = (Color)ColorConverter.ConvertFromString(hex);
                ColorPreviewBox.Background = new SolidColorBrush(color);
                LayerColor = hex;
            }
        }
        catch
        {
            // Invalid hex, keep previous
        }
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        var name = LayerNameTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Layer name cannot be empty.", "Babel", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LayerName = name;
        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

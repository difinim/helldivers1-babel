using System;
using System.Windows;
using System.Windows.Media;
using Babel.Core.Models;
using Babel.Core.Services;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public partial class LayerEditDialog : Window
{
    public string LayerName { get; private set; } = string.Empty;
    public string LayerColor { get; private set; } = "#FFC800";
    public bool IsRoot { get; }

    public LayerEditDialog(string initialName, string initialColor, bool isNew = false, bool isRoot = false)
    {
        InitializeComponent();

        IsRoot = isRoot;
        Title = LocalizationService.Instance.GetString(isNew ? "LayerEdit_Title_Add" : "LayerEdit_Title_Edit");
        LayerName = isRoot ? QuickChatLayer.RootLayerName : initialName;
        LayerColor = ColorHelper.NormalizeHex(initialColor);

        LayerNameTextBox.Text = LayerName;
        if (isRoot)
        {
            LayerNameTextBox.IsEnabled = false;
            LayerNameTextBox.ToolTip = "The Root layer name is permanent and cannot be changed.";
        }

        UpdateColorSquare(LayerColor);
    }

    private void UpdateColorSquare(string hex)
    {
        try
        {
            var norm = ColorHelper.NormalizeHex(hex);
            if (ColorHelper.TryParseHex(norm, out byte r, out byte g, out byte b))
            {
                ColorSquareButton.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
            }
        }
        catch { }
    }

    private void OnColorSquareButtonClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new ColorPickerDialog(LayerColor)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            LayerColor = dlg.SelectedColorHex;
            UpdateColorSquare(LayerColor);
        }
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        if (IsRoot)
        {
            LayerName = QuickChatLayer.RootLayerName;
            DialogResult = true;
            Close();
            return;
        }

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

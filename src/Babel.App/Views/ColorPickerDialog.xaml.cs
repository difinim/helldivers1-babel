using System.Windows;
using Babel.Core.Services;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public partial class ColorPickerDialog : Window
{
    public string SelectedColorHex { get; private set; }

    public ColorPickerDialog(string initialColor)
    {
        InitializeComponent();

        string locTitle = LocalizationService.Instance.GetString("ColorPicker_Title");
        Title = string.IsNullOrWhiteSpace(locTitle) || locTitle == "ColorPicker_Title" ? "Choose Color" : locTitle;

        SelectedColorHex = ColorHelper.NormalizeHex(initialColor);
        ColorPicker.OriginalColorHex = SelectedColorHex;
        ColorPicker.SelectedColorHex = SelectedColorHex;
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        SelectedColorHex = ColorHelper.NormalizeHex(ColorPicker.SelectedColorHex);
        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

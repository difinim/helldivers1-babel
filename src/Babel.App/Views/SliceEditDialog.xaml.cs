using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Babel.Core.Models;
using Babel.Core.Services;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public partial class SliceEditDialog : Window
{
    public string SliceName { get; private set; } = string.Empty;
    public string MessageText { get; private set; } = string.Empty;

    public SliceEditDialog(RadialSlice slice)
    {
        InitializeComponent();

        string dirCode = slice.Direction.GetDirectionCode();
        Title = string.Format(LocalizationService.Instance.GetString("SliceEdit_Title"), dirCode);

        DirectionCodeBadge.Text = dirCode;
        DirectionNameText.Text = $"{slice.Direction} — {slice.Shortcut}";

        SliceNameTextBox.Text = slice.SliceName;
        MessageTextBox.Text = slice.MessageText;
        UpdateCharCount();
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
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0x6C, 0x75)); // Red
        }
        else if (count >= 250)
        {
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00)); // Yellow
        }
        else
        {
            CharCountText.Foreground = new SolidColorBrush(Color.FromRgb(0x73, 0x79, 0x88)); // Gray
        }
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        SliceNameTextBox.Text = string.Empty;
        MessageTextBox.Text = string.Empty;
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        SliceName = SliceNameTextBox.Text?.Trim() ?? string.Empty;
        MessageText = MessageTextBox.Text?.TrimEnd() ?? string.Empty;
        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace Babel.App.Views;

public enum PresetNameDialogMode
{
    Create,
    Rename,
    Clone
}

public partial class PresetNameDialog : Window
{
    private readonly HashSet<string> _existingNames;
    public string PresetName { get; private set; } = string.Empty;

    public PresetNameDialog(HashSet<string> existingNames, string initialName = "", bool isRename = false)
        : this(existingNames, initialName, isRename ? PresetNameDialogMode.Rename : PresetNameDialogMode.Create)
    {
    }

    public PresetNameDialog(HashSet<string> existingNames, string initialName, PresetNameDialogMode mode)
    {
        InitializeComponent();
        _existingNames = existingNames;

        string titleResource = mode switch
        {
            PresetNameDialogMode.Rename => "PresetName_Title_Rename",
            PresetNameDialogMode.Clone => "PresetName_Title_Clone",
            _ => "PresetName_Title_Create"
        };

        if (Application.Current?.TryFindResource(titleResource) is string localizedTitle)
        {
            Title = localizedTitle;
        }
        else
        {
            Title = mode switch
            {
                PresetNameDialogMode.Rename => "Rename Preset",
                PresetNameDialogMode.Clone => "Clone Preset",
                _ => "Create Preset"
            };
        }

        PresetNameTextBox.Text = initialName;
        Loaded += (_, _) =>
        {
            PresetNameTextBox.Focus();
            PresetNameTextBox.SelectAll();
        };
    }

    private void OnTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (ErrorTextBlock != null && ErrorTextBlock.Visibility == Visibility.Visible)
        {
            ErrorTextBlock.Visibility = Visibility.Collapsed;
        }
    }

    private void OnTextBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OnConfirmClicked(sender, e);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            OnCancelClicked(sender, e);
        }
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        string name = PresetNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ShowError("Preset name cannot be empty.");
            return;
        }

        if (_existingNames.Contains(name))
        {
            ShowError("A preset with this name already exists.");
            return;
        }

        PresetName = name;
        DialogResult = true;
        Close();
    }

    private void ShowError(string message)
    {
        if (ErrorTextBlock != null)
        {
            ErrorTextBlock.Text = message;
            ErrorTextBlock.Visibility = Visibility.Visible;
            PresetNameTextBox.Focus();
        }
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

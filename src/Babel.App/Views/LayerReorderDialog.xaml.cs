using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Babel.Core.Models;

namespace Babel.App.Views;

public class LayerItemViewModel
{
    public QuickChatLayer Layer { get; }
    public string Name => Layer.Name;
    public Brush ColorBrush { get; }

    public LayerItemViewModel(QuickChatLayer layer)
    {
        Layer = layer;
        Brush brush = Brushes.Gold;
        try
        {
            if (!string.IsNullOrWhiteSpace(layer.Color))
            {
                var hex = layer.Color.StartsWith('#') ? layer.Color : "#" + layer.Color;
                brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            }
        }
        catch { }
        ColorBrush = brush;
    }
}

public partial class LayerReorderDialog : Window
{
    public ObservableCollection<LayerItemViewModel> Items { get; } = new();
    public List<QuickChatLayer> ResultLayers { get; private set; } = new();

    public LayerReorderDialog(IEnumerable<QuickChatLayer> layers)
    {
        InitializeComponent();

        foreach (var l in layers)
        {
            Items.Add(new LayerItemViewModel(l));
        }

        LayersListBox.ItemsSource = Items;
        if (Items.Count > 0)
        {
            LayersListBox.SelectedIndex = 0;
        }
        UpdateButtons();
    }

    private void OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        int idx = LayersListBox.SelectedIndex;
        UpButton.IsEnabled = idx > 0;
        DownButton.IsEnabled = idx >= 0 && idx < Items.Count - 1;
        DeleteButton.IsEnabled = idx >= 0 && Items.Count > 1;
    }

    private void OnUpClicked(object sender, RoutedEventArgs e)
    {
        int idx = LayersListBox.SelectedIndex;
        if (idx > 0)
        {
            var item = Items[idx];
            Items.RemoveAt(idx);
            Items.Insert(idx - 1, item);
            LayersListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnDownClicked(object sender, RoutedEventArgs e)
    {
        int idx = LayersListBox.SelectedIndex;
        if (idx >= 0 && idx < Items.Count - 1)
        {
            var item = Items[idx];
            Items.RemoveAt(idx);
            Items.Insert(idx + 1, item);
            LayersListBox.SelectedIndex = idx + 1;
        }
    }

    private void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        int idx = LayersListBox.SelectedIndex;
        if (idx >= 0 && Items.Count > 1)
        {
            Items.RemoveAt(idx);
            LayersListBox.SelectedIndex = Math.Min(idx, Items.Count - 1);
        }
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        ResultLayers = Items.Select(vm => vm.Layer).ToList();
        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

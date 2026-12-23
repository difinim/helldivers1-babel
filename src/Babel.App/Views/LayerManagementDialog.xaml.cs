using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Babel.Core.Models;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public class LayerItemViewModel : INotifyPropertyChanged
{
    public QuickChatLayer Layer { get; }
    public string Name => Layer.Name;
    public Brush ColorBrush { get; private set; } = Brushes.Gold;
    public Visibility IsRootVisibility => Layer.IsRoot ? Visibility.Visible : Visibility.Collapsed;

    public LayerItemViewModel(QuickChatLayer layer)
    {
        Layer = layer;
        UpdateBrush();
    }

    public void Refresh()
    {
        UpdateBrush();
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ColorBrush));
        OnPropertyChanged(nameof(IsRootVisibility));
    }

    private void UpdateBrush()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(Layer.Color))
            {
                var hex = Layer.Color.StartsWith('#') ? Layer.Color : "#" + Layer.Color;
                ColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            }
        }
        catch { }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class LayerManagementDialog : Window
{
    public ObservableCollection<LayerItemViewModel> Items { get; } = new();
    public List<QuickChatLayer> ResultLayers { get; private set; } = new();

    public LayerManagementDialog(IEnumerable<QuickChatLayer> layers)
    {
        InitializeComponent();

        // Create working clones of the layers so edits/additions/deletions can be safely cancelled
        string json = QuickChatJsonHelper.ExportLayers(layers);
        var clonedLayers = QuickChatJsonHelper.ParseLayers(json);

        // Ensure root layer exists
        BabelConfig.EnsureRootLayerMigrated(clonedLayers);

        foreach (var l in clonedLayers)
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
        var selected = LayersListBox.SelectedItem as LayerItemViewModel;
        AddButton.IsEnabled = true;
        EditButton.IsEnabled = selected != null;
        DeleteButton.IsEnabled = selected != null && !selected.Layer.IsRoot;
    }

    private void OnAddClicked(object sender, RoutedEventArgs e)
    {
        int nextIndex = Items.Count + 1;
        string suggestedColor = QuickChatLayer.GetPaletteColorForIndex(nextIndex);
        var dlg = new LayerEditDialog($"Layer {nextIndex}", suggestedColor, isNew: true)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            var newLayer = new QuickChatLayer(dlg.LayerName, dlg.LayerColor, isRoot: false);
            var vm = new LayerItemViewModel(newLayer);
            Items.Add(vm);
            LayersListBox.SelectedItem = vm;
            UpdateButtons();
        }
    }

    private void OnEditClicked(object sender, RoutedEventArgs e)
    {
        if (LayersListBox.SelectedItem is not LayerItemViewModel vm) return;
        var dlg = new LayerEditDialog(vm.Layer.Name, vm.Layer.Color, isNew: false, isRoot: vm.Layer.IsRoot)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            vm.Layer.Name = dlg.LayerName;
            vm.Layer.Color = dlg.LayerColor;
            vm.Refresh();
        }
    }

    private void OnLayersListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (LayersListBox.SelectedItem != null)
        {
            OnEditClicked(sender, e);
        }
    }

    private void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (LayersListBox.SelectedItem is not LayerItemViewModel vm) return;
        if (vm.Layer.IsRoot)
        {
            MessageBox.Show(this, "The Root layer cannot be deleted.", "Babel", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int idx = LayersListBox.SelectedIndex;
        Items.Remove(vm);
        if (Items.Count > 0)
        {
            LayersListBox.SelectedIndex = Math.Clamp(idx, 0, Items.Count - 1);
        }
        UpdateButtons();
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        // Defensive check: Root layer must always exist
        if (!Items.Any(i => i.Layer.IsRoot))
        {
            var root = QuickChatLayer.CreateRootLayer();
            Items.Insert(0, new LayerItemViewModel(root));
        }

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

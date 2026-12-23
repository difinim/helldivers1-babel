using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Babel.Core.Models;
using Babel.Core.Utilities;

namespace Babel.App.Views;

public class PresetItemViewModel : INotifyPropertyChanged
{
    private string _name;
    private bool _isDefault;

    public string Id { get; }
    public QuickChatPreset? OriginalPreset { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsDefault
    {
        get => _isDefault;
        set
        {
            if (_isDefault != value)
            {
                _isDefault = value;
                OnPropertyChanged();
            }
        }
    }

    public List<QuickChatLayer> Layers { get; set; }

    public PresetItemViewModel(QuickChatPreset preset)
    {
        OriginalPreset = preset;
        Id = preset.Id;
        _name = preset.Name;
        _isDefault = preset.IsDefault;

        // Deep clone layers so modifications/deletions don't affect existing state until confirmed
        string json = QuickChatJsonHelper.ExportLayers(preset.Layers ?? BabelConfig.CreateDefaultLayers());
        Layers = QuickChatJsonHelper.ParseLayers(json);
        BabelConfig.EnsureRootLayerMigrated(Layers);
    }

    public PresetItemViewModel(string name, List<QuickChatLayer> layers, bool isDefault = false)
    {
        OriginalPreset = null;
        Id = Guid.NewGuid().ToString("N");
        _name = name;
        _isDefault = isDefault;

        string json = QuickChatJsonHelper.ExportLayers(layers ?? BabelConfig.CreateDefaultLayers());
        Layers = QuickChatJsonHelper.ParseLayers(json);
        BabelConfig.EnsureRootLayerMigrated(Layers);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class PresetManagementDialog : Window
{
    public ObservableCollection<PresetItemViewModel> Items { get; } = new();
    public List<QuickChatPreset> ResultPresets { get; private set; } = new();
    public string SelectedPresetId { get; private set; } = string.Empty;
    public string DefaultPresetId { get; private set; } = string.Empty;

    public PresetManagementDialog(IEnumerable<QuickChatPreset> presets, string? initialSelectedId = null, string? defaultPresetId = null)
    {
        InitializeComponent();

        foreach (var p in presets)
        {
            var vm = new PresetItemViewModel(p);
            if (!string.IsNullOrWhiteSpace(defaultPresetId) && string.Equals(p.Id, defaultPresetId, StringComparison.OrdinalIgnoreCase))
            {
                vm.IsDefault = true;
            }
            Items.Add(vm);
        }

        // Defensive: Ensure at least one preset exists
        if (Items.Count == 0)
        {
            Items.Add(new PresetItemViewModel(new QuickChatPreset(QuickChatPreset.DefaultPresetName, BabelConfig.CreateDefaultLayers()) { IsDefault = true }));
        }

        // Ensure at least one preset is marked default
        if (!Items.Any(i => i.IsDefault))
        {
            Items[0].IsDefault = true;
        }

        PresetsListBox.ItemsSource = Items;

        var selected = Items.FirstOrDefault(i => i.Id == initialSelectedId) ?? Items[0];
        PresetsListBox.SelectedItem = selected;
        UpdateButtons();
    }

    private void OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var selected = PresetsListBox.SelectedItem as PresetItemViewModel;
        CreateButton.IsEnabled = true;
        CloneButton.IsEnabled = selected != null;
        RenameButton.IsEnabled = selected != null;
        MakeDefaultButton.IsEnabled = selected != null && !selected.IsDefault;
        // The dialer must have at least one preset existing
        DeleteButton.IsEnabled = selected != null && Items.Count > 1;
    }

    private void OnCreateClicked(object sender, RoutedEventArgs e)
    {
        var existingNames = Items.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dlg = new PresetNameDialog(existingNames, initialName: "", isRename: false)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            var vm = new PresetItemViewModel(dlg.PresetName, BabelConfig.CreateDefaultLayers());
            Items.Add(vm);
            PresetsListBox.SelectedItem = vm;
            UpdateButtons();
        }
    }

    private void OnCloneClicked(object sender, RoutedEventArgs e)
    {
        if (PresetsListBox.SelectedItem is not PresetItemViewModel origin) return;

        var existingNames = Items.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string suggestedName = $"{origin.Name} (Copy)";
        if (existingNames.Contains(suggestedName))
        {
            int counter = 2;
            while (existingNames.Contains($"{origin.Name} (Copy {counter})"))
            {
                counter++;
            }
            suggestedName = $"{origin.Name} (Copy {counter})";
        }

        var dlg = new PresetNameDialog(existingNames, suggestedName, PresetNameDialogMode.Clone)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            var clonedLayers = QuickChatPreset.CloneLayers(origin.Layers);
            var vm = new PresetItemViewModel(dlg.PresetName, clonedLayers);
            Items.Add(vm);
            PresetsListBox.SelectedItem = vm;
            UpdateButtons();
        }
    }

    private void OnRenameClicked(object sender, RoutedEventArgs e)
    {
        if (PresetsListBox.SelectedItem is not PresetItemViewModel vm) return;
        var existingNames = Items.Where(i => i != vm).Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dlg = new PresetNameDialog(existingNames, initialName: vm.Name, isRename: true)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            vm.Name = dlg.PresetName;
        }
    }

    private void OnPresetsListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PresetsListBox.SelectedItem != null)
        {
            OnRenameClicked(sender, e);
        }
    }

    private void OnMakeDefaultClicked(object sender, RoutedEventArgs e)
    {
        if (PresetsListBox.SelectedItem is not PresetItemViewModel selected) return;

        foreach (var item in Items)
        {
            item.IsDefault = (item == selected);
        }

        UpdateButtons();
    }

    private void OnDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (PresetsListBox.SelectedItem is not PresetItemViewModel vm) return;
        if (Items.Count <= 1)
        {
            MessageBox.Show(this, "The dialer must have at least one preset.", "Babel", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        bool wasDefault = vm.IsDefault;
        int idx = PresetsListBox.SelectedIndex;
        Items.Remove(vm);
        if (Items.Count > 0)
        {
            if (wasDefault && !Items.Any(i => i.IsDefault))
            {
                Items[0].IsDefault = true;
            }
            PresetsListBox.SelectedIndex = Math.Clamp(idx, 0, Items.Count - 1);
        }
        UpdateButtons();
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        // Defensive check: at least one preset must exist
        if (Items.Count == 0)
        {
            Items.Add(new PresetItemViewModel(new QuickChatPreset(QuickChatPreset.DefaultPresetName, BabelConfig.CreateDefaultLayers()) { IsDefault = true }));
        }

        if (!Items.Any(i => i.IsDefault))
        {
            Items[0].IsDefault = true;
        }

        var defaultItem = Items.FirstOrDefault(i => i.IsDefault) ?? Items[0];
        DefaultPresetId = defaultItem.Id;

        ResultPresets = Items.Select(vm =>
        {
            var p = vm.OriginalPreset ?? new QuickChatPreset { Id = vm.Id };
            p.Name = vm.Name;
            p.Layers = vm.Layers;
            p.IsDefault = vm.IsDefault;
            return p;
        }).ToList();

        var currentSelected = PresetsListBox.SelectedItem as PresetItemViewModel;
        SelectedPresetId = currentSelected?.Id ?? ResultPresets[0].Id;

        DialogResult = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}

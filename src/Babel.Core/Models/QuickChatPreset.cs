using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Babel.Core.Models;

/// <summary>
/// Represents a named preset of dialer message layers.
/// </summary>
public class QuickChatPreset : INotifyPropertyChanged
{
    public const string DefaultPresetName = "default";

    private string _name = DefaultPresetName;
    private bool _isDefault;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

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

    public List<QuickChatLayer> Layers { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public QuickChatPreset()
    {
    }

    public QuickChatPreset(string name, List<QuickChatLayer>? layers = null)
    {
        Name = name;
        Layers = layers ?? BabelConfig.CreateDefaultLayers();
    }

    /// <summary>
    /// Creates a deep copy of layers, preserving all slices, arrangements, messages, and remapping layer IDs and links.
    /// </summary>
    public static List<QuickChatLayer> CloneLayers(List<QuickChatLayer> sourceLayers)
    {
        if (sourceLayers == null || sourceLayers.Count == 0)
        {
            return BabelConfig.CreateDefaultLayers();
        }

        string json = Utilities.QuickChatJsonHelper.ExportLayers(sourceLayers);
        var clonedLayers = Utilities.QuickChatJsonHelper.ParseLayers(json);
        BabelConfig.EnsureRootLayerMigrated(clonedLayers);

        var idMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var layer in clonedLayers)
        {
            var newId = Guid.NewGuid().ToString("N");
            idMap[layer.Id] = newId;
            layer.Id = newId;
        }

        foreach (var layer in clonedLayers)
        {
            foreach (var slice in layer.Slices)
            {
                if (slice.SlotType == RadialSlotType.Layer && !string.IsNullOrEmpty(slice.TargetLayerId))
                {
                    if (idMap.TryGetValue(slice.TargetLayerId, out var newTargetId))
                    {
                        slice.TargetLayerId = newTargetId;
                    }
                }
            }
        }

        return clonedLayers;
    }
}

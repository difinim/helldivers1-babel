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
}

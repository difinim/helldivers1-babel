using System;
using System.Collections.Generic;
using System.Linq;

namespace Babel.Core.Models;

public class QuickChatLayer
{
    public const string RootLayerName = "Root layer";

    public static readonly string[] PlayerColorPalette =
    [
        "#FFC800", // P1 Gold
        "#50A0FF", // P2 Blue
        "#B450FF", // P3 Purple
        "#50FFDC"  // P4 Cyan
    ];

    private string _name = RootLayerName;
    private bool _isRoot;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name
    {
        get => IsRoot ? RootLayerName : _name;
        set => _name = IsRoot ? RootLayerName : (string.IsNullOrWhiteSpace(value) ? "Layer" : value);
    }

    public string Color { get; set; } = PlayerColorPalette[0];

    public bool IsRoot
    {
        get => _isRoot;
        set
        {
            _isRoot = value;
            if (value)
            {
                _name = RootLayerName;
            }
        }
    }

    public List<RadialSlice> Slices { get; set; } = new();

    public QuickChatLayer()
    {
        EnsureAllSlicesExist();
    }

    public QuickChatLayer(string name, string color, bool isRoot = false)
    {
        IsRoot = isRoot;
        Name = isRoot ? RootLayerName : name;
        Color = color;
        EnsureAllSlicesExist();
    }

    public void EnsureAllSlicesExist()
    {
        var existingDirections = new HashSet<RadialSliceDirection>(Slices.Select(s => s.Direction));
        foreach (RadialSliceDirection dir in Enum.GetValues<RadialSliceDirection>())
        {
            if (!existingDirections.Contains(dir))
            {
                Slices.Add(new RadialSlice(dir));
            }
        }
        Slices.Sort((a, b) => a.Direction.CompareTo(b.Direction));
    }

    public RadialSlice GetSlice(RadialSliceDirection direction)
    {
        var slice = Slices.FirstOrDefault(s => s.Direction == direction);
        if (slice == null)
        {
            slice = new RadialSlice(direction);
            Slices.Add(slice);
            Slices.Sort((a, b) => a.Direction.CompareTo(b.Direction));
        }
        return slice;
    }

    public static string GetPaletteColorForIndex(int layerIndex)
    {
        int idx = (layerIndex - 1) % PlayerColorPalette.Length;
        if (idx < 0) idx += PlayerColorPalette.Length;
        return PlayerColorPalette[idx];
    }

    public static string GetRandomPaletteColor(string? excludeColor = null)
    {
        var candidates = PlayerColorPalette;
        if (!string.IsNullOrEmpty(excludeColor))
        {
            var filtered = candidates.Where(c => !string.Equals(c, excludeColor, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (filtered.Length > 0) candidates = filtered;
        }
        return candidates[Random.Shared.Next(candidates.Length)];
    }

    public static QuickChatLayer CreateRootLayer(string? name = null, string? color = null)
    {
        var layer = new QuickChatLayer
        {
            IsRoot = true,
            Name = RootLayerName,
            Color = color ?? PlayerColorPalette[0]
        };
        foreach (var slice in layer.Slices)
        {
            slice.Clear();
        }
        return layer;
    }

    public static QuickChatLayer CreateDefaultLayer(int index = 1, string? name = null, string? color = null)
    {
        var layer = new QuickChatLayer
        {
            Name = name ?? $"Layer {index}",
            Color = color ?? GetPaletteColorForIndex(index),
            IsRoot = false
        };

        if (index == 1)
        {
            layer.GetSlice(RadialSliceDirection.North).SetMessage("Moving to objective!", "Objective");
            layer.GetSlice(RadialSliceDirection.NorthEast).SetMessage("Clear the area / Incoming stratagem!", "Clear Area");
            layer.GetSlice(RadialSliceDirection.East).SetMessage("Calling in Reinforcements!", "Reinforce");
            layer.GetSlice(RadialSliceDirection.SouthEast).SetMessage("Hold position / Stay here!", "Hold");
            layer.GetSlice(RadialSliceDirection.South).SetMessage("Negative / Cancel that!", "Negative");
            layer.GetSlice(RadialSliceDirection.SouthWest).SetMessage("Affirmative / Roger that!", "Affirmative");
            layer.GetSlice(RadialSliceDirection.West).SetMessage("Fall back / Retreat now!", "Retreat");
            layer.GetSlice(RadialSliceDirection.NorthWest).SetMessage("Watch out! Danger / Heavy enemy!", "Danger");
        }

        return layer;
    }
}

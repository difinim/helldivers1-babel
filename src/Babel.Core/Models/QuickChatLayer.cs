using System;
using System.Collections.Generic;
using System.Linq;

namespace Babel.Core.Models;

public class QuickChatLayer
{
    public static readonly string[] PlayerColorPalette =
    [
        "#FFC800", // P1 Gold
        "#50A0FF", // P2 Blue
        "#B450FF", // P3 Purple
        "#50FFDC"  // P4 Cyan
    ];

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Layer 1";
    public string Color { get; set; } = PlayerColorPalette[0];
    public List<RadialSlice> Slices { get; set; } = new();

    public QuickChatLayer()
    {
        EnsureAllSlicesExist();
    }

    public QuickChatLayer(string name, string color)
    {
        Name = name;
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

    public static QuickChatLayer CreateDefaultLayer(int index = 1, string? name = null, string? color = null)
    {
        var layer = new QuickChatLayer
        {
            Name = name ?? $"Layer {index}",
            Color = color ?? GetPaletteColorForIndex(index)
        };

        if (index == 1)
        {
            layer.GetSlice(RadialSliceDirection.North).MessageText = "Moving to objective!";
            layer.GetSlice(RadialSliceDirection.North).SliceName = "Objective";

            layer.GetSlice(RadialSliceDirection.NorthEast).MessageText = "Clear the area / Incoming stratagem!";
            layer.GetSlice(RadialSliceDirection.NorthEast).SliceName = "Clear Area";

            layer.GetSlice(RadialSliceDirection.East).MessageText = "Calling in Reinforcements!";
            layer.GetSlice(RadialSliceDirection.East).SliceName = "Reinforce";

            layer.GetSlice(RadialSliceDirection.SouthEast).MessageText = "Hold position / Stay here!";
            layer.GetSlice(RadialSliceDirection.SouthEast).SliceName = "Hold";

            layer.GetSlice(RadialSliceDirection.South).MessageText = "Negative / Cancel that!";
            layer.GetSlice(RadialSliceDirection.South).SliceName = "Negative";

            layer.GetSlice(RadialSliceDirection.SouthWest).MessageText = "Affirmative / Roger that!";
            layer.GetSlice(RadialSliceDirection.SouthWest).SliceName = "Affirmative";

            layer.GetSlice(RadialSliceDirection.West).MessageText = "Fall back / Retreat now!";
            layer.GetSlice(RadialSliceDirection.West).SliceName = "Retreat";

            layer.GetSlice(RadialSliceDirection.NorthWest).MessageText = "Watch out! Danger / Heavy enemy!";
            layer.GetSlice(RadialSliceDirection.NorthWest).SliceName = "Danger";
        }

        return layer;
    }
}

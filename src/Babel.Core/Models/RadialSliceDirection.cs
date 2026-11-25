using System.Text.Json.Serialization;

namespace Babel.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RadialSliceDirection
{
    North,
    NorthEast,
    East,
    SouthEast,
    South,
    SouthWest,
    West,
    NorthWest
}

public static class RadialSliceExtensions
{
    public static string GetDefaultShortcut(this RadialSliceDirection direction) => direction switch
    {
        RadialSliceDirection.North => "NumPad8",
        RadialSliceDirection.NorthEast => "NumPad9",
        RadialSliceDirection.East => "NumPad6",
        RadialSliceDirection.SouthEast => "NumPad3",
        RadialSliceDirection.South => "NumPad2",
        RadialSliceDirection.SouthWest => "NumPad1",
        RadialSliceDirection.West => "NumPad4",
        RadialSliceDirection.NorthWest => "NumPad7",
        _ => string.Empty
    };

    public static string GetDirectionCode(this RadialSliceDirection direction) => direction switch
    {
        RadialSliceDirection.North => "N",
        RadialSliceDirection.NorthEast => "NE",
        RadialSliceDirection.East => "E",
        RadialSliceDirection.SouthEast => "SE",
        RadialSliceDirection.South => "S",
        RadialSliceDirection.SouthWest => "SW",
        RadialSliceDirection.West => "W",
        RadialSliceDirection.NorthWest => "NW",
        _ => string.Empty
    };
}

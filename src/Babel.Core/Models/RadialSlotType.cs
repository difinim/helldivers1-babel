using System.Text.Json.Serialization;

namespace Babel.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RadialSlotType
{
    Empty,
    Message,
    Layer
}

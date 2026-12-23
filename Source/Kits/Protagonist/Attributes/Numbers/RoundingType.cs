using System.Text.Json.Serialization;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>How an attribute's value is made whole, last of all; halves go away from zero.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RoundingType>))]
public enum RoundingType : byte
{
    [JsonStringEnumMemberName("nearest")]
    Nearest,

    [JsonStringEnumMemberName("down")]
    Down,

    [JsonStringEnumMemberName("up")]
    Up,

    [JsonStringEnumMemberName("none")]
    None,
}

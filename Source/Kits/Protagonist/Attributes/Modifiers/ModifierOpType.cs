using System.Text.Json.Serialization;

namespace Straylight.Kits.Attributes.Modifiers;

/// <summary>What a line does to a number: every sum is made first, then every product, and the last thing set wins over both.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ModifierOpType>))]
public enum ModifierOpType : byte
{
    [JsonStringEnumMemberName("add")]
    Add,

    [JsonStringEnumMemberName("times")]
    Times,

    [JsonStringEnumMemberName("set")]
    Set,
}

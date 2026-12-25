using System.Text.Json.Serialization;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>When a check that failed may be rolled again. What passed is kept, but for one always open.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CheckAgainType>))]
public enum CheckAgainType : byte
{
    /// <summary>Once the number and its bonuses stand better against the difficulty than they did at the failure.</summary>
    [JsonStringEnumMemberName("better")]
    Better,

    [JsonStringEnumMemberName("never")]
    Never,

    /// <summary>Always, a pass too, each try with dice of its own.</summary>
    [JsonStringEnumMemberName("always")]
    Always,
}

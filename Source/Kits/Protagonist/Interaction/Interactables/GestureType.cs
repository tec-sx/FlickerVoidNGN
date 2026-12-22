using System.Text.Json.Serialization;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>How an offer is done: a press, a hold for its seconds, presses mashed inside its seconds, resting the focus on it, or at once.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GestureType>))]
public enum GestureType : byte
{
    [JsonStringEnumMemberName("press")]
    Press,

    [JsonStringEnumMemberName("hold")]
    Hold,

    [JsonStringEnumMemberName("mash")]
    Mash,

    [JsonStringEnumMemberName("hover")]
    Hover,

    [JsonStringEnumMemberName("automatic")]
    Automatic,
}

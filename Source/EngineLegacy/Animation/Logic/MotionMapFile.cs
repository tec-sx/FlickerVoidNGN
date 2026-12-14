using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// A motion map (<c>.fvmotions</c>): how one character, or a held item, does the motions setups name: each motion's entries, by
/// tags, and the transitions between motions. Maps stack, the top first, and the game pushes and pops them while playing.
/// </summary>
public sealed class MotionMapFile
{
    public const string Extension = ".fvmotions";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    public Dictionary<string, List<MotionEntry>> Motions { get; set; } = [];

    public List<MotionTransition> Transitions { get; set; } = [];
}

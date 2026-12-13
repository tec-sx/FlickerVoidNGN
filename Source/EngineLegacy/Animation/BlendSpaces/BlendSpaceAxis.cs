using System.Text.Json.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

/// <summary>
/// One dimension of a blend space: its name, which is the parameter and the graph pin that set it, what it measures, and how far
/// it reaches; the examples widen a range that does not hold them.
/// </summary>
public sealed class BlendSpaceAxis
{
    public string Name { get; set; } = "";

    public BlendSpaceMeasure Measure { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? Minimum { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? Maximum { get; set; }
}

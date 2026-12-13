using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Skeletons;

/// <summary>
/// A <c>Name.fvskeleton</c> file: the joints in parent-first order with their rest pose, the named masks that pick parts of
/// the body with soft weights, how the joints mirror, and which joints take their clips' translations. <see cref="Skeleton"/>
/// reads it.
/// </summary>
public sealed class SkeletonFile
{
    public const string Extension = ".fvskeleton";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    /// <summary>Every joint after its parent; the first has none.</summary>
    public List<SkeletonFileJoint> Joints { get; set; } = [];

    /// <summary>Named parts of the body, such as <c>UpperBody</c>, which blends and joint levels of detail pick by name.</summary>
    public Dictionary<string, SkeletonFileMask> Masks { get; set; } = [];

    /// <summary>The mirror plane and the pairs the <c>_l</c> and <c>_r</c> endings don't find.</summary>
    public SkeletonFileMirror Mirror { get; set; } = new();

    /// <summary>
    /// The joints whose translation clips move, by name, where <c>*</c> stands for any letters; every other joint keeps the length
    /// of the character's own bones, so one clip fits bodies of other proportions.
    /// </summary>
    public List<string> Translated { get; set; } = ["root", "pelvis", "ik_*"];
}

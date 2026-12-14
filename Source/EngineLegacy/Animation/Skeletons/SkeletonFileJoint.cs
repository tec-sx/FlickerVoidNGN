using System.Numerics;
using System.Text.Json.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Skeletons;

/// <summary>A joint of a <see cref="SkeletonFile"/>: its name, its parent's, and its rest place in the parent.</summary>
public sealed class SkeletonFileJoint
{
    public required string Name { get; set; }

    /// <summary>The parent's name, listed before this joint; null for the root.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Parent { get; set; }

    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    public Vector3 Translation { get; set; }

    public Vector3 Scale { get; set; } = Vector3.One;
}

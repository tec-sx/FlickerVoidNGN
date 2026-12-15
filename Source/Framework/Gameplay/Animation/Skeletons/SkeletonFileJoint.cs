using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>A joint of a <see cref="SkeletonFile"/>: its name, its parent's, and its rest place in the parent.</summary>
public sealed class SkeletonFileJoint
{
    public string Name = string.Empty;

    /// <summary>The parent's name, listed before this joint; null for the root.</summary>
    public string? Parent;

    public Quaternion Rotation = Quaternion.Identity;

    public Vector3 Translation;

    public Vector3 Scale = Vector3.One;
}

using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>A place a procedural node reaches or looks at, in the character's skeleton space, with how much it counts.</summary>
public readonly struct RigTarget
{
    public readonly Vector3 Position;

    public readonly Quaternion Rotation;

    public readonly bool HasRotation;

    public readonly float Weight;

    public RigTarget(Vector3 position, Quaternion rotation, bool hasRotation, float weight)
    {
        Position = position;
        Rotation = rotation;
        HasRotation = hasRotation;
        Weight = weight;
    }
}

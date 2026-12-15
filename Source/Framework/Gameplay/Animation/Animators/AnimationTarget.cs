using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>A place in the world a character's procedural nodes reach for or look at, its rotation when it has one, and how much it counts.</summary>
public readonly struct AnimationTarget
{
    public readonly Vector3 Position;

    public readonly Quaternion Rotation;

    public readonly bool HasRotation;

    public readonly float Weight;

    public AnimationTarget(Vector3 position, Quaternion rotation, bool hasRotation = false, float weight = 1)
    {
        Position = position;
        Rotation = rotation;
        HasRotation = hasRotation;
        Weight = weight;
    }

    /// <summary>A point to reach or look at, with no rotation.</summary>
    public static AnimationTarget At(Vector3 position, float weight = 1)
    {
        return new AnimationTarget(position, Quaternion.Identity, false, weight);
    }
}

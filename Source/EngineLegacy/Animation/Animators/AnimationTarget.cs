using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>A place in the world a character's procedural nodes reach for or look at, its rotation when it has one, and how much it counts.</summary>
public readonly record struct AnimationTarget(Vector3 Position, Quaternion Rotation, bool HasRotation = false, float Weight = 1)
{
    /// <summary>A point to reach or look at, with no rotation.</summary>
    public static AnimationTarget At(Vector3 position, float weight = 1) => new(position, Quaternion.Identity, false, weight);
}

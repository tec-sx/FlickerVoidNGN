using System.Numerics;

namespace FlickerVoid.EngineLegacy.Runtime.Components;

/// <summary>
/// Root motion an animation hands to what moves the entity, a character's mover, in place of moving its transform itself: the
/// world's metres moved and the turn since the mover last took them, which it takes on its next step through its own paths and
/// ground.
/// </summary>
public struct RootMotionHandover
{
    public RootMotionHandover()
    {
    }

    public Vector3 Moved { get; set; }

    public Quaternion Turned { get; set; } = Quaternion.Identity;

    /// <summary>Whether there is motion to take.</summary>
    public readonly bool IsEmpty => Moved == Vector3.Zero && Turned == Quaternion.Identity;
}

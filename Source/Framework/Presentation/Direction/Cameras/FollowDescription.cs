using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// How an entity follows another: where it wants to be from its target (in the world's axes, or turning with the target), how long
/// it takes to catch up, how far behind it may fall, and where it looks. <see cref="Of"/> gives the defaults scene files leave out.
/// </summary>
public struct FollowDescription
{
    public Entity Target;
    public Vector3 Offset;

    /// <summary>Whether the offset turns with the target, so a follower stays behind it.</summary>
    public bool InTargetSpace;

    /// <summary>Seconds to come 95% of the way to its place; 0 keeps it there.</summary>
    public float Settle;

    /// <summary>Metres it may fall behind its place at most; 0 for no bound.</summary>
    public float MaxLag;

    public FollowLookType Look;

    /// <summary>The point it looks at, from the target's place.</summary>
    public Vector3 LookOffset;

    /// <summary>Seconds a turn takes to come 95% of the way; 0 turns at once.</summary>
    public float TurnSettle;

    public static FollowDescription Of(Entity target)
    {
        FollowDescription description = new FollowDescription();
        description.Target = target;
        return description;
    }
}

using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// An arm from a pivot on a target to the entity at its end, a camera most often: its length and turn (yaw about up, pitch down from
/// level, in degrees), whether the turn is from behind the target, the pitch's limits, the ball it keeps clear of walls with, and how
/// it eases. <see cref="Of"/> gives the defaults scene files leave out.
/// </summary>
public struct BoomDescription
{
    public Entity Target;

    /// <summary>The pivot from the target's place, in the world's axes: a shoulder's height.</summary>
    public Vector3 Offset;

    public float Length;
    public float Yaw;
    public float Pitch;

    /// <summary>Whether the yaw is from behind the target, so the arm swings round as the target turns.</summary>
    public bool TurnsWithTarget;

    public float MinPitch;
    public float MaxPitch;

    /// <summary>The radius of the ball cast along the arm; the arm is pulled in to where it meets a body.</summary>
    public float Radius;

    /// <summary>The bodies the arm keeps clear of; none never pulls it in.</summary>
    public LayerMask Layers;

    /// <summary>Seconds the pivot takes to come 95% of the way to its target.</summary>
    public float Settle;

    /// <summary>Seconds a turn takes to come 95% of the way.</summary>
    public float TurnSettle;

    /// <summary>Seconds the arm takes to come 95% of the way back out once a wall is gone; it is pulled in at once.</summary>
    public float ReturnSettle;

    public static BoomDescription Of(Entity target)
    {
        BoomDescription description = new BoomDescription();
        description.Target = target;
        description.Length = 4;
        description.Pitch = 20;
        description.MinPitch = -80;
        description.MaxPitch = 80;
        description.Radius = 0.2f;
        description.Layers = LayerMask.Of(PhysicsLayerType.Static);
        description.ReturnSettle = 0.3f;
        return description;
    }
}

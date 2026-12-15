using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// How an entity rides a rail laid on another, a camera on a dolly track most often: what drives it along, how far ahead of its
/// target, where it looks, and how it eases. <see cref="Of"/> gives the defaults scene files leave out.
/// </summary>
public struct CameraRailDescription
{
    /// <summary>The entity whose rail it rides.</summary>
    public Entity Rail;

    public CameraRailDriveType Drive;
    public Entity Target;

    /// <summary>Metres along the rail it keeps ahead of the point nearest its target; behind when below 0.</summary>
    public float Ahead;

    /// <summary>Where it goes when driven by distance, until code or a sequence sets another.</summary>
    public float Distance;

    public CameraRailLookType Look;

    /// <summary>The point it looks at, from the target's place.</summary>
    public Vector3 LookOffset;

    /// <summary>Seconds it takes along the rail to come 95% of the way; on a closed rail it goes the short way round.</summary>
    public float Settle;

    public float TurnSettle;

    /// <summary>A rider on the rail: driven by the target with one, by distance and looking along the rail without.</summary>
    public static CameraRailDescription Of(Entity rail, Entity target)
    {
        CameraRailDescription description = new CameraRailDescription();
        description.Rail = rail;
        description.Target = target;
        if (target.IsNone)
        {
            description.Drive = CameraRailDriveType.Distance;
            description.Look = CameraRailLookType.Along;
        }

        return description;
    }
}

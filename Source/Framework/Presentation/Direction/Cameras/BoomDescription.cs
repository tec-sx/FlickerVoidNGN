using System.Numerics;
using Straylight.Framework.Gameplay.Physics.Layers;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// A spring arm, as Unreal's: its entity's place is the arm's origin and its entity's turn the arm's, the camera held at the arm's
/// end <see cref="Length"/> back along the turned +Z, looking along the arm, then turned on its own by <see cref="CameraRotation"/>.
/// A turn code adds (yaw about up, pitch down from level, in degrees, the pitch inside its limits), the ball it keeps clear of walls
/// with, and how it eases. A camera follows something by being its child. <see cref="Of"/> gives the defaults scene files leave out.
/// </summary>
public struct BoomDescription
{
    public float Length;

    /// <summary>The camera's own turn at the arm's end, after the arm's.</summary>
    public Quaternion CameraRotation;

    /// <summary>The turn code adds to the arm's, such as a mouse, a stick or a sequence.</summary>
    public float Yaw;
    public float Pitch;

    public float MinPitch;
    public float MaxPitch;

    /// <summary>The radius of the ball cast along the arm; the arm is pulled in to where it meets a body.</summary>
    public float Radius;

    /// <summary>The bodies the arm keeps clear of; none never pulls it in.</summary>
    public LayerMask Layers;

    /// <summary>Seconds the origin the camera hangs from takes to come 95% of the way to the entity's place, a camera lag.</summary>
    public float Settle;

    /// <summary>Seconds a turn takes to come 95% of the way.</summary>
    public float TurnSettle;

    /// <summary>Seconds the arm takes to come 95% of the way back out once a wall is gone; it is pulled in at once.</summary>
    public float ReturnSettle;

    public static BoomDescription Of()
    {
        BoomDescription description = new BoomDescription();
        description.Length = 4;
        description.CameraRotation = Quaternion.Identity;
        description.MinPitch = -80;
        description.MaxPitch = 80;
        description.Radius = 0.2f;
        description.Layers = LayerMask.Of(PhysicsLayerType.Static);
        description.ReturnSettle = 0.3f;
        return description;
    }
}

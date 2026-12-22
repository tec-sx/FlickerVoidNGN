using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Tests.Gizmos;

/// <summary>
/// Builds a gizmo in a mode over a transform at the origin, seen by a camera in a 640x480 viewport; by default the camera looks
/// at the origin from above at an angle, so all three axes show.
/// </summary>
internal sealed class TransformGizmoTestsBuilder
{
    public const int Width = 640;
    public const int Height = 480;

    private GizmoMode _mode = GizmoMode.Move;
    private GizmoSpace _space = GizmoSpace.World;

    public TransformGizmoTestsBuilder()
    {
        Camera.LookAt(Vector3.Zero, 0.6f, -0.5f, 10);
    }

    public EditorCamera Camera { get; } = new();

    public Transform Target { get; set; } = Transform.Identity;

    public TransformGizmoTestsBuilder InMode(GizmoMode mode)
    {
        _mode = mode;
        return this;
    }

    public TransformGizmoTestsBuilder InSpace(GizmoSpace space)
    {
        _space = space;
        return this;
    }

    public TransformGizmoTestsBuilder LookingDown()
    {
        Camera.LookAt(Vector3.Zero, 0, -EditorCamera.PitchLimit, 10);
        return this;
    }

    public TransformGizmo Build()
    {
        return new TransformGizmo { Mode = _mode, Space = _space };
    }

    /// <summary>The pixel a point on the gizmo shows at, given as a direction from its centre in multiples of the handle length.</summary>
    public Vector2 PixelAt(TransformGizmo gizmo, Vector3 handleLengths)
    {
        float length = gizmo.GetHandleLength(Camera, Target.Position, Height);
        Vector3 point = Target.Position + (handleLengths * length);
        return Camera.Project(point, Width, Height);
    }

    /// <summary>A place with the parts given and the identity's for the rest.</summary>
    public static Transform Place(Vector3? position = null, Quaternion? rotation = null, Vector3? scale = null)
    {
        Transform place = Transform.Identity;
        place.Position = position ?? Vector3.Zero;
        place.Rotation = rotation ?? Quaternion.Identity;
        place.Scale = scale ?? Vector3.One;
        return place;
    }
}

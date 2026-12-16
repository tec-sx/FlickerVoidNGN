using System.Numerics;

using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class TransformGizmoTestsBuilder
{
    private GizmoModeType _mode = GizmoModeType.Move;

    public TransformGizmoTestsBuilder WithMode(GizmoModeType mode)
    {
        _mode = mode;
        return this;
    }

    /// <summary>A gizmo at the world's middle, seen from the front, square and 15 m high, on a square picture.</summary>
    public TransformGizmo Build(int size)
    {
        OrbitCamera camera = new OrbitCamera();
        camera.Yaw = 0;
        camera.Pitch = 0;
        camera.Height = 15;
        camera.Distance = 30;
        TransformGizmo gizmo = new TransformGizmo();
        gizmo.Mode = _mode;
        gizmo.Place(camera, size, size, Vector3.Zero, Quaternion.Identity);
        return gizmo;
    }
}

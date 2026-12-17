using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;

namespace Straylight.Editor.Core.Tests.Gizmos;

/// <summary>Builds an arm length arrow on a camera at the origin whose arm's origin lies along -X, seen from above at an angle in 640x480.</summary>
internal sealed class ArmLengthHandleTestsBuilder
{
    public const int Width = 640;
    public const int Height = 480;

    public ArmLengthHandleTestsBuilder()
    {
        Camera.LookAt(Vector3.Zero, 0.6f, -0.5f, 10);
    }

    public EditorCamera Camera { get; } = new EditorCamera();

    public Vector3 End { get; } = Vector3.Zero;

    public Vector3 ToOrigin { get; } = -Vector3.UnitX;

    public ArmLengthHandle Build()
    {
        return new ArmLengthHandle();
    }

    /// <summary>The pixel a point on the arrow shows at, given in shares of the arrow's length.</summary>
    public Vector2 PixelAt(ArmLengthHandle handle, float share)
    {
        float length = handle.GetArrowLength(Camera, End, Height);
        Vector3 point = End + (ToOrigin * (length * share));
        return Camera.Project(point, Width, Height);
    }

    public Vector2 PixelOf(Vector3 point)
    {
        return Camera.Project(point, Width, Height);
    }
}

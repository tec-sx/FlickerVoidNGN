using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Cameras;

/// <summary>The camera a frame is drawn from: how it sees, its view matrix (the inverse of where it stands, looking along its -Z with +Y up) and its position.</summary>
public readonly struct CameraSetup
{
    public readonly CameraProjection Projection;
    public readonly Matrix4x4 View;
    public readonly Vector3 Position;

    public CameraSetup(in CameraProjection projection, in Matrix4x4 view, Vector3 position)
    {
        Projection = projection;
        View = view;
        Position = position;
    }

    /// <summary>A camera standing at the position, turned by the rotation; its scale is left out.</summary>
    public static CameraSetup FromPose(in CameraProjection projection, Vector3 position, Quaternion rotation)
    {
        Matrix4x4 turn = Matrix4x4.CreateFromQuaternion(rotation);
        Matrix4x4 move = Matrix4x4.CreateTranslation(position);
        Matrix4x4 world = turn * move;
        Matrix4x4 view;
        Matrix4x4.Invert(world, out view);
        return new CameraSetup(projection, view, position);
    }
}

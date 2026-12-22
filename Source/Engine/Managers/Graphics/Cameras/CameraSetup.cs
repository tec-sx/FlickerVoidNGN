using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Cameras;

/// <summary>The camera a frame is drawn from: how it sees, its view matrix (the inverse of where it stands, looking along its -Z with +Y up) and its position.</summary>
public readonly struct CameraSetup
{
    public readonly CameraProjection Projection;
    public readonly Matrix4x4 View;
    public readonly Vector3 Position;

    /// <summary>
    /// Whether the renderer can draw through it: a view and a position of finite numbers, and a lens that shows something (a far
    /// plane beyond the near one; a perspective lens with a near plane above 0 and an angle between 0 and 180 degrees, or an
    /// orthographic one with a height above 0).
    /// </summary>
    public bool IsWhole
    {
        get
        {
            CameraProjection lens = Projection;
            Vector4 numbers = new Vector4(lens.OrthographicHeight, lens.FieldOfView, lens.NearPlane, lens.FarPlane);
            bool finite = Finite.Is(View) && Finite.Is(Position) && Finite.Is(numbers);
            bool deep = lens.FarPlane > lens.NearPlane;
            bool shows = lens.OrthographicHeight > 0;
            if (lens.Kind == ProjectionKind.Perspective)
            {
                shows = lens.NearPlane > 0 && lens.FieldOfView > 0 && lens.FieldOfView < 180;
            }

            return finite && deep && shows;
        }
    }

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

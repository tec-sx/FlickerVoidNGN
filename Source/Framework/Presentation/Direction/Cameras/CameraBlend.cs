using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// A picture part way from one to another: the place straight between, the turn the short way round, the lens's field, height and
/// planes between; pictures through two kinds of lens swap lenses half way.
/// </summary>
public static class CameraBlend
{
    public static CameraSetup Between(in CameraSetup from, in CameraSetup to, float weight)
    {
        if (weight <= 0)
        {
            return from;
        }

        if (weight >= 1)
        {
            return to;
        }

        Vector3 position = Vector3.Lerp(from.Position, to.Position, weight);
        Quaternion fromTurn = GetRotation(in from);
        Quaternion toTurn = GetRotation(in to);
        Quaternion turn = Quaternion.Slerp(fromTurn, toTurn, weight);
        CameraProjection lens = BetweenLenses(in from.Projection, in to.Projection, weight);
        return CameraSetup.FromPose(in lens, position, turn);
    }

    /// <summary>The way the picture's camera is turned, read from its view: the view's turn is the camera's turned back.</summary>
    public static Quaternion GetRotation(in CameraSetup setup)
    {
        Matrix4x4 view = setup.View;
        Matrix4x4 world = Matrix4x4.Identity;
        world.M11 = view.M11;
        world.M12 = view.M21;
        world.M13 = view.M31;
        world.M21 = view.M12;
        world.M22 = view.M22;
        world.M23 = view.M32;
        world.M31 = view.M13;
        world.M32 = view.M23;
        world.M33 = view.M33;
        Quaternion turn = Quaternion.CreateFromRotationMatrix(world);
        return Quaternion.Normalize(turn);
    }

    private static CameraProjection BetweenLenses(in CameraProjection from, in CameraProjection to, float weight)
    {
        if (from.Kind != to.Kind)
        {
            if (weight < 0.5f)
            {
                return from;
            }

            return to;
        }

        CameraProjection lens = to;
        lens.FieldOfView = from.FieldOfView + ((to.FieldOfView - from.FieldOfView) * weight);
        lens.OrthographicHeight = from.OrthographicHeight + ((to.OrthographicHeight - from.OrthographicHeight) * weight);
        lens.NearPlane = from.NearPlane + ((to.NearPlane - from.NearPlane) * weight);
        lens.FarPlane = from.FarPlane + ((to.FarPlane - from.FarPlane) * weight);
        return lens;
    }
}

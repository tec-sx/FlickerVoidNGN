using System;
using System.Numerics;

namespace Straylight.Editor.Core.Paint;

/// <summary>How a decal stands on a surface: facing away from it, upright on a wall and along the thing on what is level, turned by hand from there.</summary>
public static class DecalPose
{
    // How much of a surface's normal is up from where the world's up says nothing about it: 37 degrees from level.
    private const float Level = 0.8f;

    // The least of an axis' length that lies in the surface for the axis to be a way along it: two of three always have more.
    private const float LeastAlong = 0.69f;

    /// <summary>
    /// The way the top of a picture points without a turn: up the wall, or of the thing's own ways along what is level the one nearest to
    /// up on a screen whose right is given.
    /// </summary>
    public static Vector3 FindUp(Vector3 normal, in Matrix4x4 thing, Vector3 right)
    {
        if (MathF.Abs(normal.Y) < Level)
        {
            Vector3 upTheWall = Vector3.UnitY - (normal * normal.Y);
            return Vector3.Normalize(upTheWall);
        }

        Vector3 seen = Vector3.Cross(normal, right);
        seen = Vector3.Normalize(seen);
        Vector3 nearest = seen;
        float most = 0;
        Consider(new Vector3(thing.M11, thing.M12, thing.M13), normal, seen, ref nearest, ref most);
        Consider(new Vector3(thing.M21, thing.M22, thing.M23), normal, seen, ref nearest, ref most);
        Consider(new Vector3(thing.M31, thing.M32, thing.M33), normal, seen, ref nearest, ref most);
        return nearest;
    }

    /// <summary>The turn of a decal in the world whose top points up on the surface, then turned by so many degrees counterclockwise as one looks at it.</summary>
    public static Quaternion Turn(Vector3 normal, Vector3 up, float degrees)
    {
        Vector3 right = Vector3.Cross(up, normal);
        Matrix4x4 axes = Matrix4x4.Identity;
        axes.X = new Vector4(right, 0);
        axes.Y = new Vector4(up, 0);
        axes.Z = new Vector4(normal, 0);
        Quaternion upright = Quaternion.CreateFromRotationMatrix(axes);
        float radians = float.DegreesToRadians(degrees);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, radians);
        return Quaternion.Normalize(upright * turned);
    }

    /// <summary>By how many degrees a decal is turned from the way its top would point, from -180 to 180.</summary>
    public static float FindTurn(Quaternion rotation, Vector3 up)
    {
        Vector3 normal = Vector3.Transform(Vector3.UnitZ, rotation);
        Vector3 top = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 across = Vector3.Cross(up, top);
        float sine = Vector3.Dot(across, normal);
        float cosine = Vector3.Dot(up, top);
        float radians = MathF.Atan2(sine, cosine);
        return float.RadiansToDegrees(radians);
    }

    private static void Consider(Vector3 axis, Vector3 normal, Vector3 seen, ref Vector3 nearest, ref float most)
    {
        float length = axis.Length();
        if (!(length > 0))
        {
            return;
        }

        axis /= length;
        Vector3 along = axis - (normal * Vector3.Dot(axis, normal));
        float share = along.Length();
        if (share < LeastAlong)
        {
            return;
        }

        along /= share;
        float toward = Vector3.Dot(along, seen);
        if (MathF.Abs(toward) > most)
        {
            most = MathF.Abs(toward);
            nearest = toward > 0 ? along : -along;
        }
    }
}

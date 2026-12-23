using System.Numerics;

namespace Straylight.Editor.Core.Props;

/// <summary>A flat side a prop is worked on: how far out it is, which way it looks, and what is to the right and up for who stands before it.</summary>
public struct PropFace
{
    public Vector3 Normal;
    public Vector3 Across;
    public Vector3 Up;

    /// <summary>How far along the normal it lies.</summary>
    public float Level;

    /// <summary>The side that looks along the axis nearest to the normal; one that looks up has its top at the back.</summary>
    public static PropFace Of(Vector3 normal, float level)
    {
        PropFace face = new PropFace();
        face.Normal = GetAxis(normal);
        face.Level = level;
        face.Up = Vector3.UnitY;
        if (face.Normal.Y > 0)
        {
            face.Up = -Vector3.UnitZ;
        }
        else if (face.Normal.Y < 0)
        {
            face.Up = Vector3.UnitZ;
        }

        face.Across = Vector3.Cross(face.Up, face.Normal);
        return face;
    }

    /// <summary>The axis of the prop a direction is nearest to.</summary>
    public static Vector3 GetAxis(Vector3 way)
    {
        Vector3 size = Vector3.Abs(way);
        if (size.X > size.Y && size.X > size.Z)
        {
            return new Vector3(System.MathF.Sign(way.X), 0, 0);
        }

        if (size.Y >= size.Z)
        {
            return new Vector3(0, System.MathF.CopySign(1, way.Y), 0);
        }

        return new Vector3(0, 0, System.MathF.Sign(way.Z));
    }

    /// <summary>Where a point is on it, to the right and up.</summary>
    public readonly Vector2 ToFlat(Vector3 point)
    {
        return new Vector2(Vector3.Dot(point, Across), Vector3.Dot(point, Up));
    }

    /// <summary>The point of the prop at a place on it, so far out of it.</summary>
    public readonly Vector3 ToPoint(Vector2 flat, float over)
    {
        return (Across * flat.X) + (Up * flat.Y) + (Normal * (Level + over));
    }
}

using System;
using System.Numerics;

namespace Straylight.Framework.Graphics.Solids;

/// <summary>
/// A round wall that a shared texture runs along as if it were unrolled, though the solids that make it have flat faces: the axis it
/// stands round, the way from there to its middle, the angle from its middle back to its start and between which distances its faces lie.
/// </summary>
public readonly struct TextureBend : IEquatable<TextureBend>
{
    // The cosine of the most a face's middle lies aside of its way from the axis, in the coarsest half circle.
    private const float LeastTurned = 0.7f;

    public readonly Vector2 Centre;
    public readonly Vector2 Way;
    public readonly float Start;
    public readonly float Near;
    public readonly float Far;

    public TextureBend(Vector2 centre, Vector2 way, float start, float near, float far)
    {
        Centre = centre;
        Way = way;
        Start = start;
        Near = near;
        Far = far;
    }

    /// <summary>Whether an upright face, by its normal and a place in its middle, is one of the round wall's, and how far it lies from the axis.</summary>
    public bool TryFind(Vector3 normal, Vector3 middle, out float away)
    {
        Vector2 radius = new Vector2(middle.X, middle.Z) - Centre;
        Vector2 faces = new Vector2(normal.X, normal.Z);
        away = MathF.Abs(Vector2.Dot(radius, faces));
        if (away < Near || away > Far || away < radius.Length() * LeastTurned)
        {
            return false;
        }

        float angle = GetAngle(middle);
        return MathF.Abs(angle) < MathF.Abs(Start);
    }

    /// <summary>How far along the wall a place on such a face lies, measured on from where the straight wall before it ends.</summary>
    public float Measure(Vector3 normal, float away, Vector3 place)
    {
        // Seen from outside a face runs on against the angle, one that looks at the axis with it.
        Vector2 radius = new Vector2(place.X, place.Z) - Centre;
        float way = -1;
        if ((radius.X * normal.X) + (radius.Y * normal.Z) < 0)
        {
            way = 1;
        }

        float cos = MathF.Cos(Start);
        float sin = MathF.Sin(Start);
        Vector2 first = new Vector2((Way.X * cos) - (Way.Y * sin), (Way.X * sin) + (Way.Y * cos));
        Vector2 along = new Vector2(-first.Y, first.X) * way;
        float angle = GetAngle(place);
        return Vector2.Dot(Centre, along) + (way * away * (angle - Start));
    }

    public bool Equals(TextureBend other)
    {
        return Centre == other.Centre && Way == other.Way && Start == other.Start && Near == other.Near && Far == other.Far;
    }

    public override bool Equals(object? other)
    {
        return other is TextureBend && Equals((TextureBend)other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Centre, Way, Start, Near, Far);
    }

    private float GetAngle(Vector3 place)
    {
        Vector2 radius = new Vector2(place.X, place.Z) - Centre;
        float across = (Way.X * radius.Y) - (Way.Y * radius.X);
        float along = Vector2.Dot(Way, radius);
        return MathF.Atan2(across, along);
    }
}

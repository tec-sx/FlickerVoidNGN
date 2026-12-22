using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Extensions.Gameplay.Character.Stances;

/// <summary>
/// Works out where a character stands to reach a point with a limb: in front of what it reaches, at the distance its limb reaches
/// the point at nine tenths of its length, on its own side of a face, clear of a swinging leaf, facing the point. Pure numbers.
/// </summary>
public static class StanceSolver
{
    /// <summary>The share of its length a limb reaches at.</summary>
    public const float Stretch = 0.9f;

    /// <summary>The least share of the limb's length the point is ahead of the shoulder.</summary>
    public const float MinAhead = 0.35f;

    /// <summary>The share of its shoulder's height a character likes to touch at.</summary>
    public const float ComfortHeight = 0.8f;

    /// <summary>How far from the comfortable height it touches, as a share of the limb's length.</summary>
    public const float ComfortBand = 0.4f;

    /// <summary>Metres kept between the character's front and a face.</summary>
    public const float FrontMargin = 0.05f;

    /// <summary>Metres kept between the character's front and a swinging leaf.</summary>
    public const float SweepMargin = 0.05f;

    /// <summary>
    /// The stance of the body toward the target, for a character standing at <paramref name="from"/> with its back the flat way
    /// <paramref name="back"/> points; a body without a limb stands <paramref name="fallbackDistance"/> away.
    /// </summary>
    public static Stance Solve(in StanceBody body, in StanceTarget target, Vector3 from, Vector3 back, float fallbackDistance)
    {
        float ground = from.Y;
        Vector3 reach = FitHeight(in body, in target, ground);
        Vector3 position;
        if (target.HasStand)
        {
            position = new Vector3(target.Stand.X, ground, target.Stand.Z);
        }
        else
        {
            position = FindPosition(in body, in target, reach, from, back, fallbackDistance);
        }

        Quaternion rotation = Face(position, reach, back);
        float shortBy = 0;
        if (body.HasLimb)
        {
            Vector3 local = new Vector3(body.ShoulderAside, body.ShoulderUp, body.ShoulderAhead);
            Vector3 shoulder = position + Vector3.Transform(local, rotation);
            shortBy = MathF.Max(0, Vector3.Distance(shoulder, reach) - body.Limb);
        }

        return new Stance(position, rotation, reach, shortBy);
    }

    /// <summary>
    /// The target's point at the height that suits the body standing on <paramref name="ground"/>: near its comfortable height,
    /// within the target's span; a body without a limb touches the point where it is.
    /// </summary>
    public static Vector3 FitHeight(in StanceBody body, in StanceTarget target, float ground)
    {
        float y = target.Reach.Y;
        if (body.HasLimb)
        {
            float comfy = ground + (ComfortHeight * body.ShoulderUp);
            float band = ComfortBand * body.Limb;
            y = Math.Clamp(y, comfy - band, comfy + band);
            y = Math.Clamp(y, target.Reach.Y - target.Span, target.Reach.Y + target.Span);
        }

        return new Vector3(target.Reach.X, y, target.Reach.Z);
    }

    private static Vector3 FindPosition(in StanceBody body, in StanceTarget target, Vector3 reach, Vector3 from, Vector3 back, float fallbackDistance)
    {
        float distance = fallbackDistance;
        if (body.HasLimb)
        {
            float dy = reach.Y - (from.Y + body.ShoulderUp);
            float stretch = Stretch * body.Limb;
            float least = MinAhead * body.Limb;
            float squared = (stretch * stretch) - (dy * dy) - (body.ShoulderAside * body.ShoulderAside);
            float ahead = MathF.Sqrt(MathF.Max(squared, least * least));
            distance = body.ShoulderAhead + ahead;
        }

        Vector3 face = Flat(target.Face);
        bool faced = face.LengthSquared() > 1e-8f;
        Vector3 away = Flat(from - reach);
        Vector3 direction;
        if (!faced)
        {
            direction = Side(away, back);
        }
        else
        {
            face = Vector3.Normalize(face);
            direction = face;
            if (target.TwoSided && Vector3.Dot(away, face) < 0)
            {
                direction = -face;
            }

            distance = MathF.Max(distance, body.Front + FrontMargin);
            if (target.HasSweep)
            {
                Clear(in body, in target, reach, face, ref direction, ref distance);
            }
        }

        Vector3 ground = Flat(reach) + (direction * distance);
        return new Vector3(ground.X, from.Y, ground.Z);
    }

    /// <summary>The way from the point to stand without a face: the side it comes from, or behind it when it is on the point.</summary>
    private static Vector3 Side(Vector3 away, Vector3 back)
    {
        if (away.Length() >= 0.01f)
        {
            return Vector3.Normalize(away);
        }

        Vector3 behind = Flat(back);
        if (behind.LengthSquared() < 1e-8f)
        {
            return -Vector3.UnitZ;
        }

        return Vector3.Normalize(behind);
    }

    /// <summary>On the side a leaf sweeps: round toward its free edge, far enough that the body's front is out of its arc.</summary>
    private static void Clear(in StanceBody body, in StanceTarget target, Vector3 reach, Vector3 face, ref Vector3 direction, ref float distance)
    {
        Vector3 swept = target.SweepsFront ? face : -face;
        Vector3 along = Flat(reach - target.Pivot);
        if (Vector3.Dot(direction, swept) <= 0 || along.LengthSquared() < 1e-8f)
        {
            return;
        }

        Vector3 toFree = Vector3.Normalize(along);
        direction = Vector3.Normalize(direction + toFree);
        float clear = target.Radius + SweepMargin;
        float onto = Vector3.Dot(along, direction);
        float root = (onto * onto) - along.LengthSquared() + (clear * clear);
        float gap = 0;
        if (root > 0)
        {
            gap = MathF.Max(0, -onto + MathF.Sqrt(root));
        }

        distance = MathF.Max(distance, body.Front + FrontMargin + gap);
    }

    /// <summary>The yaw that faces from the position to the point; facing away from <paramref name="back"/> when it stands on it.</summary>
    private static Quaternion Face(Vector3 position, Vector3 point, Vector3 back)
    {
        Vector3 way = Flat(point - position);
        if (way.LengthSquared() < 1e-8f)
        {
            way = -Flat(back);
        }

        if (way.LengthSquared() < 1e-8f)
        {
            return Quaternion.Identity;
        }

        float yaw = MathF.Atan2(way.X, way.Z);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
    }

    private static Vector3 Flat(Vector3 vector)
    {
        return new Vector3(vector.X, 0, vector.Z);
    }
}

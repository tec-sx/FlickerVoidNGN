using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>
/// Easing toward a goal by the frame's seconds, the same at any frame rate: a settle is the seconds it takes to come 95% of the way,
/// and a settle of 0 or less is there at once. Every lag and smoothed turn of Direction's tools goes through it.
/// </summary>
public static class Damping
{
    /// <summary>The share of the way gone in the seconds.</summary>
    public static float Factor(float seconds, float settle)
    {
        if (settle <= 0)
        {
            return 1;
        }

        if (seconds <= 0)
        {
            return 0;
        }

        return 1 - MathF.Exp(-3 * seconds / settle);
    }

    public static float Toward(float value, float goal, float seconds, float settle)
    {
        float share = Factor(seconds, settle);
        return value + ((goal - value) * share);
    }

    public static Vector3 Toward(Vector3 value, Vector3 goal, float seconds, float settle)
    {
        float share = Factor(seconds, settle);
        return Vector3.Lerp(value, goal, share);
    }

    /// <summary>A turn toward another, the short way round.</summary>
    public static Quaternion Toward(Quaternion value, Quaternion goal, float seconds, float settle)
    {
        float share = Factor(seconds, settle);
        if (share >= 1)
        {
            return goal;
        }

        return Quaternion.Normalize(Quaternion.Slerp(value, goal, share));
    }

    /// <summary>An angle in degrees toward another the short way round, kept whole (350 toward 10 goes to 370).</summary>
    public static float TowardAngle(float degrees, float goal, float seconds, float settle)
    {
        float way = Wrap(goal - degrees);
        float share = Factor(seconds, settle);
        return degrees + (way * share);
    }

    /// <summary>The angle in degrees brought into -180 to 180.</summary>
    public static float Wrap(float degrees)
    {
        float wrapped = degrees - (360 * MathF.Floor((degrees + 180) / 360));
        return wrapped;
    }
}

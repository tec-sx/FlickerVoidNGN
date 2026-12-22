using System;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// The outline of an opening's corner as points in the corner's own box: X is how far from the opening's side the point is, Y how
/// far from its top or bottom, both from 0 to 1. The outline runs from (0, 1) on the side to (1, 0) on the top or bottom; the wall's
/// material lies between it and the corner (0, 0). Each profile is one function, as an easing curve is.
/// </summary>
public static class CornerOutline
{
    /// <summary>Points to a quarter turn of a curved profile.</summary>
    public const int Segments = 12;

    /// <summary>Writes the outline's points into <paramref name="points"/>; how many, at most <see cref="Segments"/> + 1.</summary>
    public static int Write(CornerProfileType profile, float amount, Span<Vector2> points)
    {
        if (profile == CornerProfileType.Straight)
        {
            points[0] = new Vector2(0, 1);
            points[1] = new Vector2(1, 0);
            return 2;
        }

        float radius = 1;
        float end = MathF.PI / 2;
        if (profile == CornerProfileType.Pointed && amount > 0)
        {
            // The side of a pointed arch: an arc of a circle wider than the corner, cut where it has come across the corner's width.
            radius = 1 + amount;
            float cosine = 1 - (1 / radius);
            end = MathF.Acos(cosine);
        }

        float endSine = MathF.Sin(end);
        for (int i = 0; i <= Segments; i++)
        {
            float angle = end * i / Segments;
            float sine = MathF.Sin(angle);
            float cosine = MathF.Cos(angle);
            Vector2 point;
            if (profile == CornerProfileType.Scooped)
            {
                point = new Vector2(sine, cosine);
            }
            else
            {
                float x = radius - (radius * cosine);
                float y = 1 - (sine / endSine);
                point = new Vector2(x, y);
            }

            points[i] = point;
        }

        points[0] = new Vector2(0, 1);
        points[Segments] = new Vector2(1, 0);
        return Segments + 1;
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// An opening's outline as points across its wall (X along the wall, Y up), run counter-clockwise from its bottom left: the box with
/// each shaped corner's outline in place of its corner; and the outline clipped to a box, grown by a width, or split into bands, as a
/// door's leaf, its window and a frame round the hole are made from it.
/// </summary>
public static class OpeningOutline
{
    private const float Tiny = 1e-5f;

    /// <summary>The outline of a box from left to right and bottom to top with the corners given in metres, into the list.</summary>
    public static void Write(float left, float right, float bottom, float top, in OpeningShape corners, List<Vector2> into)
    {
        into.Clear();
        Span<Vector2> profile = stackalloc Vector2[CornerOutline.Segments + 1];
        AddCorner(new Vector2(left, bottom), 1, 1, corners.BottomLeft, false, profile, into);
        AddCorner(new Vector2(right, bottom), -1, 1, corners.BottomRight, true, profile, into);
        AddCorner(new Vector2(right, top), -1, -1, corners.TopRight, false, profile, into);
        AddCorner(new Vector2(left, top), 1, -1, corners.TopLeft, true, profile, into);
        RemoveRepeats(into);
    }

    /// <summary>The opening's own outline, X from its middle and Y from its foot.</summary>
    public static void Write(in OpeningShape shape, List<Vector2> into)
    {
        float half = shape.Width / 2;
        float height = shape.Top - shape.Bottom;
        Write(-half, half, 0, height, in shape, into);
    }

    /// <summary>The part of the polygon inside the box, into the list; empty when none of it is.</summary>
    public static void Clip(List<Vector2> polygon, float left, float right, float bottom, float top, List<Vector2> into, List<Vector2> spare)
    {
        into.Clear();
        for (int i = 0; i < polygon.Count; i++)
        {
            into.Add(polygon[i]);
        }

        ClipSide(into, spare, 0, left, true);
        ClipSide(into, spare, 0, right, false);
        ClipSide(into, spare, 1, bottom, true);
        ClipSide(into, spare, 1, top, false);
        RemoveRepeats(into);
    }

    /// <summary>The polygon, run counter-clockwise, grown outwards by the width at every edge, its corners mitred.</summary>
    public static void Grow(List<Vector2> polygon, float width, List<Vector2> into)
    {
        into.Clear();
        int count = polygon.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 before = polygon[(i + count - 1) % count];
            Vector2 here = polygon[i];
            Vector2 after = polygon[(i + 1) % count];
            Vector2 first = Outward(before, here);
            Vector2 second = Outward(here, after);
            float meet = 1 + Vector2.Dot(first, second);
            Vector2 mitre = (first + second) / Math.Max(meet, 0.2f);
            into.Add(here + (mitre * width));
        }
    }

    /// <summary>Twice the polygon's area, above zero when it runs counter-clockwise.</summary>
    public static float GetArea(List<Vector2> polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % polygon.Count];
            sum += (current.X * next.Y) - (current.Y * next.X);
        }

        return sum;
    }

    // The way out of an edge of a counter-clockwise polygon: its right.
    private static Vector2 Outward(Vector2 from, Vector2 to)
    {
        Vector2 edge = to - from;
        float length = edge.Length();
        if (length < Tiny)
        {
            return Vector2.Zero;
        }

        return new Vector2(edge.Y / length, -edge.X / length);
    }

    // A corner of the box at the point, its inside along X and Y the signs given: the point itself when square, else its outline,
    // from the side to the top or bottom, or the other way round.
    private static void AddCorner(Vector2 corner, float inwardX, float inwardY, OpeningCorner shape, bool backwards, Span<Vector2> profile, List<Vector2> into)
    {
        if (shape.IsSquare)
        {
            into.Add(corner);
            return;
        }

        int count = CornerOutline.Write(shape.Profile, shape.Amount, profile);
        for (int step = 0; step < count; step++)
        {
            int at = step;
            if (backwards)
            {
                at = count - 1 - step;
            }

            Vector2 point = profile[at];
            float x = corner.X + (inwardX * point.X * shape.Across);
            float y = corner.Y + (inwardY * point.Y * shape.Up);
            into.Add(new Vector2(x, y));
        }
    }

    // Keeps the part of the polygon on one side of a line across X (axis 0) or Y (axis 1): above the value when keepAbove.
    private static void ClipSide(List<Vector2> polygon, List<Vector2> spare, int axis, float value, bool keepAbove)
    {
        spare.Clear();
        int count = polygon.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % count];
            float here = Side(current, axis, value, keepAbove);
            float there = Side(next, axis, value, keepAbove);
            if (here >= 0)
            {
                spare.Add(current);
            }

            if ((here >= 0) != (there >= 0))
            {
                float share = here / (here - there);
                spare.Add(Vector2.Lerp(current, next, share));
            }
        }

        polygon.Clear();
        for (int i = 0; i < spare.Count; i++)
        {
            polygon.Add(spare[i]);
        }
    }

    private static float Side(Vector2 point, int axis, float value, bool keepAbove)
    {
        float coordinate = point.X;
        if (axis == 1)
        {
            coordinate = point.Y;
        }

        if (keepAbove)
        {
            return coordinate - value;
        }

        return value - coordinate;
    }

    private static void RemoveRepeats(List<Vector2> polygon)
    {
        for (int i = polygon.Count - 1; i >= 0 && polygon.Count > 1; i--)
        {
            int previous = i - 1;
            if (previous < 0)
            {
                previous = polygon.Count - 1;
            }

            if (previous != i && Vector2.DistanceSquared(polygon[i], polygon[previous]) < Tiny * Tiny)
            {
                polygon.RemoveAt(i);
            }
        }
    }
}

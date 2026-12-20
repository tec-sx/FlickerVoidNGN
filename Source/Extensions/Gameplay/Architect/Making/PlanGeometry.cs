using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Gameplay.Architect.Making;

/// <summary>
/// The shapes a storey's plan makes across the floor, without Booleans: each wall's centre line and its two sides, mitred where two
/// walls meet, and polygons' areas, offsets and insides. Points across the floor are X and Z, written as a Vector2's X and Y.
/// Ported from the old building tool's plan geometry.
/// </summary>
public static class PlanGeometry
{
    /// <summary>How far a mitre's corner may stand from the wall's corner, in wall thicknesses, before the end is cut square.</summary>
    public const float MitreLimit = 4;

    public static Vector2 Left(Vector2 direction)
    {
        return new Vector2(-direction.Y, direction.X);
    }

    public static float Cross(Vector2 first, Vector2 second)
    {
        return (first.X * second.Y) - (first.Y * second.X);
    }

    public static Vector2 PointOf(PlanCorner corner)
    {
        return new Vector2(corner.X, corner.Z);
    }

    /// <summary>Where the line through <paramref name="first"/> along <paramref name="firstDirection"/> meets the other; false for parallel lines.</summary>
    public static bool Meet(Vector2 first, Vector2 firstDirection, Vector2 second, Vector2 secondDirection, out Vector2 met)
    {
        float cross = Cross(firstDirection, secondDirection);
        met = first;
        if (MathF.Abs(cross) < 1e-6f)
        {
            return false;
        }

        Vector2 between = second - first;
        float t = Cross(between, secondDirection) / cross;
        met = first + (firstDirection * t);
        return true;
    }

    /// <summary>The wall's centre line from its start corner to its end corner; false for a wall with a missing corner.</summary>
    public static bool TryGetLine(PlanStorey storey, PlanWall wall, out Vector2 start, out Vector2 end)
    {
        start = Vector2.Zero;
        end = Vector2.Zero;
        PlanCorner? from = storey.FindCorner(wall.From);
        PlanCorner? to = storey.FindCorner(wall.To);
        if (from is null || to is null)
        {
            return false;
        }

        start = PointOf(from);
        end = PointOf(to);
        return true;
    }

    /// <summary>
    /// Where an opening stands under its building: the foot of its middle on its wall's centre line, turned so its X runs along the
    /// wall and its Z to the wall's left, as <see cref="DoorLeaf"/>'s space; false for a wall of no length.
    /// </summary>
    public static bool TryGetOpeningPlace(PlanStorey storey, PlanWall wall, in OpeningShape shape, out Transform place)
    {
        place = Transform.Identity;
        Vector2 start;
        Vector2 end;
        if (!TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-8f)
        {
            return false;
        }

        Vector2 way = Vector2.Normalize(end - start);
        Vector2 middle = start + (way * shape.Along);
        float turn = MathF.Atan2(-way.Y, way.X);
        place.Position = new Vector3(middle.X, storey.Level + shape.Bottom, middle.Y);
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        return true;
    }

    /// <summary>The way the wall's centre line leaves the corner, when it starts or ends there.</summary>
    public static Vector2 GetLeaving(PlanStorey storey, PlanWall wall, int corner)
    {
        Vector2 start;
        Vector2 end;
        if (!TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-10f)
        {
            return Vector2.UnitX;
        }

        Vector2 way = end - start;
        if (wall.To == corner)
        {
            way = start - end;
        }

        return Vector2.Normalize(way);
    }

    /// <summary>The wall this one is mitred against at the corner: the only other wall there, or the only other outside wall for an outside one.</summary>
    public static PlanWall? FindPartner(PlanStorey storey, PlanWall wall, int corner)
    {
        PlanWall? only = null;
        PlanWall? onlyOutside = null;
        int others = 0;
        int outside = 0;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall other = storey.Walls[i];
            if (other == wall || (other.From != corner && other.To != corner))
            {
                continue;
            }

            others++;
            only = other;
            if (other.Outside)
            {
                outside++;
                onlyOutside = other;
            }
        }

        if (others == 1)
        {
            return only;
        }

        if (wall.Outside && outside == 1)
        {
            return onlyOutside;
        }

        return null;
    }

    /// <summary>
    /// The wall's two sides at both ends: its left and right at the start, and its left and right at the end, both seen walking
    /// from start to end; mitred against the one other wall at a corner where two walls meet, and cut square elsewhere.
    /// </summary>
    public static void GetSides(BuildingPlan plan, PlanStorey storey, PlanWall wall, out Vector2 startLeft, out Vector2 startRight,
        out Vector2 endLeft, out Vector2 endRight)
    {
        float half = plan.GetThickness(wall) / 2;
        Vector2 leaving = GetLeaving(storey, wall, wall.From);
        Vector2 coming = GetLeaving(storey, wall, wall.To);
        GetEnd(plan, storey, wall, wall.From, leaving, half, out startLeft, out startRight);

        // Seen from the end corner the wall runs the other way, so its left there is the wall's right.
        GetEnd(plan, storey, wall, wall.To, coming, half, out endRight, out endLeft);
    }

    /// <summary>The wall's left and right side at the corner, seen walking away from it along <paramref name="leaving"/>.</summary>
    private static void GetEnd(BuildingPlan plan, PlanStorey storey, PlanWall wall, int cornerId, Vector2 leaving, float half,
        out Vector2 left, out Vector2 right)
    {
        PlanCorner corner = storey.FindCorner(cornerId)!;
        Vector2 point = PointOf(corner);
        Vector2 side = Left(leaving);
        Vector2 squareLeft = point + (side * half);
        Vector2 squareRight = point - (side * half);
        left = squareLeft;
        right = squareRight;
        PlanWall? partner = FindPartner(storey, wall, cornerId);
        if (partner is null)
        {
            return;
        }

        Vector2 other = GetLeaving(storey, partner, cornerId);
        float otherHalf = plan.GetThickness(partner) / 2;
        if (MathF.Abs(Cross(leaving, other)) < 0.02f)
        {
            return;
        }

        // Coming in along the partner and leaving along this wall, the partner's right side runs into this wall's left side.
        Vector2 otherSide = Left(other);
        Vector2 partnerRight = point - (otherSide * otherHalf);
        Vector2 partnerLeft = point + (otherSide * otherHalf);
        Vector2 mitreLeft;
        Vector2 mitreRight;
        bool metLeft = Meet(squareLeft, leaving, partnerRight, other, out mitreLeft);
        bool metRight = Meet(squareRight, leaving, partnerLeft, other, out mitreRight);
        float limit = MitreLimit * MathF.Max(half, otherHalf) * 2;
        if (!metLeft || !metRight || Vector2.Distance(mitreLeft, point) > limit || Vector2.Distance(mitreRight, point) > limit)
        {
            return;
        }

        left = mitreLeft;
        right = mitreRight;
    }

    /// <summary>Twice the polygon's area, above zero when it runs counter-clockwise (its inside on the left).</summary>
    public static float SignedArea(ReadOnlySpan<Vector2> polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % polygon.Length];
            sum += Cross(current, next);
        }

        return sum;
    }

    public static bool Contains(ReadOnlySpan<Vector2> polygon, Vector2 point)
    {
        bool inside = false;
        int previous = polygon.Length - 1;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[previous];
            if ((a.Y > point.Y) != (b.Y > point.Y))
            {
                float x = ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X;
                if (point.X < x)
                {
                    inside = !inside;
                }
            }

            previous = i;
        }

        return inside;
    }

    /// <summary>
    /// The polygon grown outwards, each edge by its own distance (<paramref name="distances"/>[i] for the edge from point i to the
    /// next), its corners where the moved edges meet.
    /// </summary>
    public static void Offset(ReadOnlySpan<Vector2> polygon, ReadOnlySpan<float> distances, Span<Vector2> grown)
    {
        int count = polygon.Length;
        float area = SignedArea(polygon);
        float outwards = -1;
        if (area < 0)
        {
            outwards = 1;
        }

        for (int i = 0; i < count; i++)
        {
            int before = (i + count - 1) % count;
            Vector2 previousEdge = polygon[i] - polygon[before];
            Vector2 nextEdge = polygon[(i + 1) % count] - polygon[i];
            Vector2 previousWay = Vector2.Normalize(previousEdge);
            Vector2 nextWay = Vector2.Normalize(nextEdge);
            Vector2 previousSide = Left(previousWay) * (outwards * distances[before]);
            Vector2 nextSide = Left(nextWay) * (outwards * distances[i]);
            Vector2 first = polygon[before] + previousSide;
            Vector2 second = polygon[i] + nextSide;
            Vector2 met;
            if (!Meet(first, previousWay, second, nextWay, out met))
            {
                met = second;
            }

            grown[i] = met;
        }
    }

    /// <summary>The outside walls' loop, corner by corner, and each edge's wall; false when the outside walls close no single loop.</summary>
    public static bool TryGetOutline(PlanStorey storey, List<PlanCorner> corners, List<PlanWall> walls)
    {
        corners.Clear();
        walls.Clear();
        PlanWall? first = null;
        int outside = 0;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            if (storey.Walls[i].Outside)
            {
                outside++;
                if (first is null)
                {
                    first = storey.Walls[i];
                }
            }
        }

        if (first is null || outside < 3)
        {
            return false;
        }

        PlanWall wall = first;
        int at = first.From;
        for (int step = 0; step < outside; step++)
        {
            PlanCorner? corner = storey.FindCorner(at);
            if (corner is null)
            {
                return false;
            }

            corners.Add(corner);
            walls.Add(wall);
            int next = wall.To;
            if (wall.To == at)
            {
                next = wall.From;
            }

            at = next;
            if (step == outside - 1)
            {
                break;
            }

            PlanWall? following = FindOtherOutside(storey, wall, at);
            if (following is null)
            {
                return false;
            }

            wall = following;
        }

        return at == first.From;
    }

    private static PlanWall? FindOtherOutside(PlanStorey storey, PlanWall wall, int corner)
    {
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall other = storey.Walls[i];
            if (other != wall && other.Outside && (other.From == corner || other.To == corner))
            {
                return other;
            }
        }

        return null;
    }
}

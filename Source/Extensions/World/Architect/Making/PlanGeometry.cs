using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// The shapes a storey's plan makes across the floor, without Booleans: each wall's centre line (straight, or an arc's pieces) and its
/// two sides, mitred where two walls meet, and polygons' areas, offsets and insides. Points across the floor are X and Z, written as a Vector2's X and Y.
/// </summary>
public static class PlanGeometry
{
    /// <summary>How far a mitre's corner may stand from the wall's corner, in wall thicknesses, before the end is cut square.</summary>
    public const float MitreLimit = 4;

    // What lies on a round wall, its paper and the edge of a floor in it, stands off it by less than this.
    private const float BendReach = 0.02f;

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

    /// <summary>The wall's centre line from its start corner to its end corner: two points, or an arc's points; false for a wall with a missing corner.</summary>
    public static bool TryGetPath(PlanStorey storey, PlanWall wall, List<Vector2> path)
    {
        path.Clear();
        Vector2 start;
        Vector2 end;
        if (!TryGetLine(storey, wall, out start, out end))
        {
            return false;
        }

        WritePath(start, end, wall.Bulge, wall.Segments, path);
        return true;
    }

    /// <summary>The centre line from <paramref name="start"/> to <paramref name="end"/>, bent so its middle stands <paramref name="bulge"/> to the left, in so many pieces.</summary>
    public static void WritePath(Vector2 start, Vector2 end, float bulge, int segments, List<Vector2> path)
    {
        path.Clear();
        Vector2 chord = end - start;
        float length = chord.Length();
        float reach = MathF.Abs(bulge);
        if (reach < 1e-4f || length < 1e-4f)
        {
            path.Add(start);
            path.Add(end);
            return;
        }

        Vector2 centre;
        float radius;
        float startAngle;
        float sweep;
        GetArc(start, end, bulge, out centre, out radius, out startAngle, out sweep);
        int count = Math.Max(PlanWall.MinimumSegments, segments);
        path.Add(start);
        for (int step = 1; step < count; step++)
        {
            float angle = startAngle + (sweep * step / count);
            Vector2 round = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            path.Add(centre + (round * radius));
        }

        path.Add(end);
    }

    /// <summary>The round wall between two corners bent by the bulge, whose faces a texture runs along, its thickness given.</summary>
    public static TextureBend GetBend(Vector2 start, Vector2 end, float bulge, int segments, float thickness)
    {
        Vector2 centre;
        float radius;
        float startAngle;
        float sweep;
        GetArc(start, end, bulge, out centre, out radius, out startAngle, out sweep);
        float middle = startAngle + (sweep / 2);
        Vector2 way = new Vector2(MathF.Cos(middle), MathF.Sin(middle));
        int count = Math.Max(PlanWall.MinimumSegments, segments);
        float away = radius * MathF.Cos(sweep / (2 * count));
        float reach = (thickness / 2) + BendReach;
        return new TextureBend(centre, way, -sweep / 2, away - reach, away + reach);
    }

    // The arc through both corners whose middle stands the bulge off the chord's middle.
    private static void GetArc(Vector2 start, Vector2 end, float bulge, out Vector2 centre, out float radius, out float startAngle, out float sweep)
    {
        Vector2 chord = end - start;
        float length = chord.Length();
        float reach = MathF.Abs(bulge);
        float half = length / 2;
        radius = ((half * half) + (bulge * bulge)) / (2 * reach);
        Vector2 middle = (start + end) / 2;
        Vector2 left = Left(chord / length);
        float side = MathF.Sign(bulge);
        centre = middle - (left * (side * (radius - reach)));
        startAngle = MathF.Atan2(start.Y - centre.Y, start.X - centre.X);
        float endAngle = MathF.Atan2(end.Y - centre.Y, end.X - centre.X);
        Vector2 top = middle + (left * bulge);
        float topAngle = MathF.Atan2(top.Y - centre.Y, top.X - centre.X);
        sweep = Wrap(endAngle - startAngle);
        float toTop = Wrap(topAngle - startAngle);
        if (MathF.Sign(sweep) != MathF.Sign(toTop) || MathF.Abs(toTop) > MathF.Abs(sweep))
        {
            sweep = sweep - (MathF.Sign(sweep) * MathF.Tau);
        }
    }

    private static float Wrap(float angle)
    {
        while (angle > MathF.PI)
        {
            angle = angle - MathF.Tau;
        }

        while (angle < -MathF.PI)
        {
            angle = angle + MathF.Tau;
        }

        return angle;
    }

    public static float GetLength(List<Vector2> path)
    {
        float length = 0;
        for (int i = 1; i < path.Count; i++)
        {
            length += Vector2.Distance(path[i - 1], path[i]);
        }

        return length;
    }

    /// <summary>The point the distance along the path, and the way the path runs there; the distance is held to the path.</summary>
    public static Vector2 GetAlong(List<Vector2> path, float distance, out Vector2 way)
    {
        way = Vector2.UnitX;
        if (path.Count == 0)
        {
            return Vector2.Zero;
        }

        if (path.Count == 1)
        {
            return path[0];
        }

        float left = Math.Max(distance, 0);
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 piece = path[i] - path[i - 1];
            float length = piece.Length();
            if (left <= length || i == path.Count - 1)
            {
                if (length > 1e-6f)
                {
                    way = piece / length;
                }

                float held = Math.Min(left, length);
                return path[i - 1] + (way * held);
            }

            left -= length;
        }

        return path[path.Count - 1];
    }

    /// <summary>The distance along the path of the point on it nearest to <paramref name="point"/>, and how far that is.</summary>
    public static float Project(List<Vector2> path, Vector2 point, out float distance)
    {
        distance = float.MaxValue;
        float along = 0;
        float walked = 0;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 start = path[i - 1];
            Vector2 piece = path[i] - start;
            float length = piece.Length();
            float t = 0;
            if (length > 1e-6f)
            {
                t = Vector2.Dot(point - start, piece) / (length * length);
                t = Math.Clamp(t, 0, 1);
            }

            Vector2 nearest = start + (piece * t);
            float away = Vector2.Distance(nearest, point);
            if (away < distance)
            {
                distance = away;
                along = walked + (t * length);
            }

            walked += length;
        }

        return along;
    }

    /// <summary>
    /// Where an opening stands under its building: the foot of its middle on its wall's centre line, turned so its X runs along the
    /// wall there and its Z to the wall's left, as <see cref="DoorLeaf"/>'s space; false for a wall of no length.
    /// </summary>
    public static bool TryGetOpeningPlace(PlanStorey storey, PlanWall wall, in OpeningShape shape, out Transform place)
    {
        place = Transform.Identity;
        List<Vector2> path = new List<Vector2>();
        if (!TryGetPath(storey, wall, path) || GetLength(path) < 1e-4f)
        {
            return false;
        }

        Vector2 way;
        Vector2 middle = GetAlong(path, shape.Along, out way);
        float turn = MathF.Atan2(-way.Y, way.X);
        place.Position = new Vector3(middle.X, storey.Level + shape.Bottom, middle.Y);
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
        return true;
    }

    /// <summary>The way the wall's centre line leaves the corner, when it starts or ends there: along an arc's first or last piece.</summary>
    public static Vector2 GetLeaving(PlanStorey storey, PlanWall wall, int corner)
    {
        Vector2 start;
        Vector2 end;
        if (!TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-10f)
        {
            return Vector2.UnitX;
        }

        if (wall.IsArc)
        {
            List<Vector2> path = new List<Vector2>();
            WritePath(start, end, wall.Bulge, wall.Segments, path);
            start = path[0];
            end = path[1];
            if (wall.To == corner)
            {
                start = path[path.Count - 1];
                end = path[path.Count - 2];
            }

            return Vector2.Normalize(end - start);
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

    /// <summary>
    /// The wall's two sides at every point of its centre line, from start to end: the ends as <see cref="GetSides(BuildingPlan,
    /// PlanStorey, PlanWall, out Vector2, out Vector2, out Vector2, out Vector2)"/>, an arc's inner points where its pieces' sides meet.
    /// </summary>
    public static void GetSides(BuildingPlan plan, PlanStorey storey, PlanWall wall, List<Vector2> path, List<Vector2> left, List<Vector2> right)
    {
        left.Clear();
        right.Clear();
        int count = path.Count;
        if (count < 2)
        {
            return;
        }

        float half = plan.GetThickness(wall) / 2;
        Vector2 startLeft;
        Vector2 startRight;
        Vector2 endLeft;
        Vector2 endRight;
        GetSides(plan, storey, wall, out startLeft, out startRight, out endLeft, out endRight);
        left.Add(startLeft);
        right.Add(startRight);
        for (int i = 1; i < count - 1; i++)
        {
            Vector2 before = path[i] - path[i - 1];
            Vector2 after = path[i + 1] - path[i];
            Vector2 leftJoin = JoinSides(path[i], before, after, half);
            Vector2 rightJoin = JoinSides(path[i], before, after, -half);
            left.Add(leftJoin);
            right.Add(rightJoin);
        }

        left.Add(endLeft);
        right.Add(endRight);
    }

    // Where the sides of two pieces meeting at the point meet, the offset to their left; the later piece's side when they run too far.
    private static Vector2 JoinSides(Vector2 point, Vector2 before, Vector2 after, float offset)
    {
        Vector2 beforeWay = Vector2.Normalize(before);
        Vector2 afterWay = Vector2.Normalize(after);
        Vector2 first = point + (Left(beforeWay) * offset);
        Vector2 second = point + (Left(afterWay) * offset);
        Vector2 met;
        if (!Meet(first, beforeWay, second, afterWay, out met) || Vector2.Distance(met, point) > MitreLimit * MathF.Abs(offset) * 2)
        {
            return second;
        }

        return met;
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

    public static void GetBounds(ReadOnlySpan<Vector2> points, out Vector2 min, out Vector2 max)
    {
        min = points[0];
        max = min;
        for (int i = 1; i < points.Length; i++)
        {
            min = Vector2.Min(min, points[i]);
            max = Vector2.Max(max, points[i]);
        }
    }

    /// <summary>How much of the line from start to end lies inside the convex polygon, which runs counter-clockwise, in metres.</summary>
    public static float GetInside(ReadOnlySpan<Vector2> polygon, Vector2 start, Vector2 end)
    {
        Vector2 way = end - start;
        float first = 0;
        float last = 1;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 corner = polygon[i];
            Vector2 edge = polygon[(i + 1) % polygon.Length] - corner;
            float at = Cross(edge, start - corner);
            float step = Cross(edge, way);
            if (MathF.Abs(step) < 1e-9f)
            {
                if (at <= 0)
                {
                    return 0;
                }

                continue;
            }

            float met = -at / step;
            if (step > 0)
            {
                first = MathF.Max(first, met);
            }
            else
            {
                last = MathF.Min(last, met);
            }
        }

        return MathF.Max(0, last - first) * way.Length();
    }

    /// <summary>Whether two edges of the outline that are not neighbours cross.</summary>
    public static bool CrossesItself(ReadOnlySpan<Vector2> outline)
    {
        int count = outline.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % count];
            for (int j = i + 2; j < count; j++)
            {
                if (i == 0 && j == count - 1)
                {
                    continue;
                }

                Vector2 c = outline[j];
                Vector2 d = outline[(j + 1) % count];
                bool parted = Cross(b - a, c - a) * Cross(b - a, d - a) < 0;
                if (parted && Cross(d - c, a - c) * Cross(d - c, b - c) < 0)
                {
                    return true;
                }
            }
        }

        return false;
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

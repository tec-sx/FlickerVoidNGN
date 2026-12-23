using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The Architect's edits of a storey's plan, ported from the old building creator: pushing a wall along its normal, moving a corner,
/// splitting a wall, drawing walls (which join the corners and walls they meet and cross), taking walls, corners and openings out,
/// adding openings, and keeping a room for every space the walls close. Openings stay at their distance along their wall.
/// </summary>
public static class PlanEdits
{
    /// <summary>How near a point must come to a corner or a wall to join it, in metres.</summary>
    public const float Join = 0.15f;

    /// <summary>How far an opening's side keeps from the end of its wall, past the wall meeting it there, in metres.</summary>
    public const float EndClearance = 0.05f;

    /// <summary>The shortest a wall may grow by a push or a corner's move, in metres.</summary>
    public const float ShortestWall = 0.1f;

    /// <summary>How near two straight walls must lie to one line, and two corners to one point, to be taken as one, in metres.</summary>
    public const float Overlap = 0.01f;

    // How many merges one pass takes at most, so a plan that keeps changing can't hold the editor.
    private const int MostMerges = 256;

    private const float Tiny = 1e-4f;

    // How far along the pushed wall's normal another wall must run for its corner to slide along it (the cosine of about 80 degrees).
    private const float SlideShare = 0.17f;

    // How many halvings find how far a push or a move may go.
    private const int SoundSteps = 20;

    /// <summary>An id no corner, wall, opening, pillar, stair or hole of the storey has.</summary>
    public static int NextId(PlanStorey storey)
    {
        int highest = 0;
        for (int i = 0; i < storey.Corners.Count; i++)
        {
            highest = Math.Max(highest, storey.Corners[i].Id);
        }

        for (int i = 0; i < storey.Walls.Count; i++)
        {
            highest = Math.Max(highest, storey.Walls[i].Id);
        }

        for (int i = 0; i < storey.Openings.Count; i++)
        {
            highest = Math.Max(highest, storey.Openings[i].Id);
        }

        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            highest = Math.Max(highest, storey.Pillars[i].Id);
        }

        for (int i = 0; i < storey.Stairs.Count; i++)
        {
            highest = Math.Max(highest, storey.Stairs[i].Id);
        }

        for (int i = 0; i < storey.Holes.Count; i++)
        {
            highest = Math.Max(highest, storey.Holes[i].Id);
        }

        return highest + 1;
    }

    /// <summary>
    /// A new storey of outside walls round the points, walked counter-clockwise across X and Z as the building kind's start is, a room
    /// in the middle; null for fewer than three points or a shape with no area.
    /// </summary>
    public static PlanStorey? MakeOutline(ReadOnlySpan<Vector2> points, float height, string room)
    {
        if (points.Length < 3)
        {
            return null;
        }

        float area = PlanGeometry.SignedArea(points);
        if (MathF.Abs(area) < Tiny)
        {
            return null;
        }

        PlanStorey storey = new PlanStorey();
        storey.Height = height;
        int count = points.Length;
        for (int i = 0; i < count; i++)
        {
            int at = i;
            if (area < 0)
            {
                at = count - 1 - i;
            }

            storey.Corners.Add(new PlanCorner(i + 1, points[at].X, points[at].Y));
        }

        for (int i = 0; i < count; i++)
        {
            int from = i + 1;
            int to = ((i + 1) % count) + 1;
            storey.Walls.Add(new PlanWall(count + i + 1, from, to, true));
        }

        Vector2 inside = GetInsidePoint(points);
        storey.Rooms.Add(new PlanRoom(room, inside.X, inside.Y));
        return storey;
    }

    /// <summary>The corner within <paramref name="radius"/> of the point, the nearest; null when there is none.</summary>
    public static PlanCorner? FindCorner(PlanStorey storey, Vector2 point, float radius)
    {
        PlanCorner? best = null;
        float nearest = radius;
        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            Vector2 at = PlanGeometry.PointOf(corner);
            float distance = Vector2.Distance(at, point);
            if (distance <= nearest)
            {
                nearest = distance;
                best = corner;
            }
        }

        return best;
    }

    /// <summary>The wall whose centre line passes within <paramref name="radius"/> of the point, with the distance along it; null for none.</summary>
    public static PlanWall? FindWall(PlanStorey storey, Vector2 point, float radius, out float along)
    {
        along = 0;
        PlanWall? best = null;
        float nearest = radius;
        List<Vector2> path = new List<Vector2>();
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if (!PlanGeometry.TryGetPath(storey, wall, path))
            {
                continue;
            }

            float distance;
            float at = PlanGeometry.Project(path, point, out distance);
            if (distance <= nearest)
            {
                nearest = distance;
                best = wall;
                along = at;
            }
        }

        return best;
    }

    /// <summary>How far along the line from start to end the point lies, clamped to it, and how far from it.</summary>
    public static float Project(Vector2 start, Vector2 end, Vector2 point, out float distance)
    {
        Vector2 line = end - start;
        float length = line.Length();
        if (length < Tiny)
        {
            distance = Vector2.Distance(start, point);
            return 0;
        }

        Vector2 way = line / length;
        Vector2 toPoint = point - start;
        float along = Math.Clamp(Vector2.Dot(toPoint, way), 0, length);
        Vector2 nearest = start + (way * along);
        distance = Vector2.Distance(nearest, point);
        return along;
    }

    /// <summary>The length of the wall's centre line: along an arc for one bent.</summary>
    public static float GetLength(PlanStorey storey, PlanWall wall)
    {
        List<Vector2> path = new List<Vector2>();
        if (!PlanGeometry.TryGetPath(storey, wall, path))
        {
            return 0;
        }

        return PlanGeometry.GetLength(path);
    }

    /// <summary>The straight length between the wall's corners: an arc's chord.</summary>
    public static float GetChord(PlanStorey storey, PlanWall wall)
    {
        Vector2 start;
        Vector2 end;
        if (!PlanGeometry.TryGetLine(storey, wall, out start, out end))
        {
            return 0;
        }

        return Vector2.Distance(start, end);
    }

    /// <summary>
    /// Bends the wall so its middle stands <paramref name="bulge"/> to its left, held to half its chord (a half circle); 0 straightens
    /// it. Its openings are kept on it.
    /// </summary>
    public static void SetBulge(PlanStorey storey, int wallId, float bulge, float clearance)
    {
        PlanWall? wall = storey.FindWall(wallId);
        if (wall is null)
        {
            return;
        }

        float half = GetChord(storey, wall) / 2;
        wall.Bulge = Math.Clamp(bulge, -half, half);
        if (MathF.Abs(wall.Bulge) < Tiny)
        {
            wall.Bulge = 0;
        }

        KeepOpenings(storey, clearance);
        SyncRooms(storey);
    }

    /// <summary>The way out of the wall's right side (outside, for an outside wall walked round counter-clockwise).</summary>
    public static Vector2 GetNormal(PlanStorey storey, PlanWall wall)
    {
        Vector2 start;
        Vector2 end;
        if (!PlanGeometry.TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < Tiny)
        {
            return Vector2.UnitY;
        }

        Vector2 chord = Vector2.Normalize(end - start);
        Vector2 left = PlanGeometry.Left(chord);
        return -left;
    }

    /// <summary>
    /// Pushes the wall along its normal by the distance. Each of its corners where one other wall meets it slides along that wall, so
    /// the pushed wall grows or shrinks to fit between angled walls; a corner where more or no walls meet moves straight. The push
    /// stops short where a wall would grow shorter than <see cref="ShortestWall"/>, the walls would cross or the outside walls would turn
    /// inside out. The openings on the walls
    /// meeting it keep their distance from the pushed wall. The distance pushed.
    /// </summary>
    public static float PushWall(PlanStorey storey, int wallId, float distance, float clearance)
    {
        List<int> walls = new List<int>();
        walls.Add(wallId);
        List<float> distances = new List<float>();
        distances.Add(distance);
        float share = PushWalls(storey, walls, distances, clearance);
        return distance * share;
    }

    /// <summary>
    /// Pushes the walls together, each along its normal by its distance, so every corner moves once: where two of them meet at an angle
    /// the corner goes where their pushed lines cross; else it slides as <see cref="PushWall"/> slides it, along the one other wall
    /// meeting it, or straight. The push stops short as one, as a single wall's does, and the openings on the other walls meeting a
    /// moved corner keep their distance from it. The share of the distances pushed, 0 to 1.
    /// </summary>
    public static float PushWalls(PlanStorey storey, IReadOnlyList<int> wallIds, IReadOnlyList<float> distances, float clearance)
    {
        List<PlanWall> walls = new List<PlanWall>();
        List<Vector2> normals = new List<Vector2>();
        List<float> pushes = new List<float>();
        bool moves = false;
        for (int i = 0; i < wallIds.Count; i++)
        {
            PlanWall? wall = storey.FindWall(wallIds[i]);
            if (wall is null || storey.FindCorner(wall.From) is null || storey.FindCorner(wall.To) is null)
            {
                continue;
            }

            walls.Add(wall);
            normals.Add(GetNormal(storey, wall));
            pushes.Add(distances[i]);
            moves = moves || MathF.Abs(distances[i]) >= Tiny;
        }

        if (!moves)
        {
            return 0;
        }

        List<PlanCorner> corners = new List<PlanCorner>();
        List<Vector2> starts = new List<Vector2>();
        List<Vector2> ways = new List<Vector2>();
        for (int i = 0; i < walls.Count; i++)
        {
            AddPushedCorner(storey, walls, normals, pushes, walls[i].From, corners, starts, ways);
            AddPushedCorner(storey, walls, normals, pushes, walls[i].To, corners, starts, ways);
        }

        List<PlanOpening> held = new List<PlanOpening>();
        List<bool> fromEnds = new List<bool>();
        List<float> kept = new List<float>();
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            PlanWall? other = storey.FindWall(opening.Wall);
            if (other is null || walls.Contains(other))
            {
                continue;
            }

            bool atFrom = HasCorner(corners, other.From);
            bool atTo = HasCorner(corners, other.To);
            if (atFrom == atTo)
            {
                continue;
            }

            float before = opening.Along;
            if (!atFrom)
            {
                float length = GetLength(storey, other);
                before = length - opening.Along;
            }

            held.Add(opening);
            fromEnds.Add(atFrom);
            kept.Add(before);
        }

        float area = GetOutlineArea(storey);
        float share = 1;
        PlaceCorners(corners, starts, ways, share);
        if (!IsSound(storey, area))
        {
            float low = 0;
            float high = 1;
            for (int step = 0; step < SoundSteps; step++)
            {
                float middle = (low + high) / 2;
                PlaceCorners(corners, starts, ways, middle);
                if (IsSound(storey, area))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            share = low;
            PlaceCorners(corners, starts, ways, share);
        }

        for (int i = 0; i < held.Count; i++)
        {
            PlanOpening opening = held[i];
            opening.Along = kept[i];
            if (!fromEnds[i])
            {
                PlanWall other = storey.FindWall(opening.Wall)!;
                float length = GetLength(storey, other);
                opening.Along = length - kept[i];
            }
        }

        KeepOpenings(storey, clearance);
        return share;
    }

    // Adds the corner, once, with where it starts and how far it moves at the whole push.
    private static void AddPushedCorner(PlanStorey storey, List<PlanWall> walls, List<Vector2> normals, List<float> pushes, int cornerId,
        List<PlanCorner> corners, List<Vector2> starts, List<Vector2> ways)
    {
        if (HasCorner(corners, cornerId))
        {
            return;
        }

        PlanCorner corner = storey.FindCorner(cornerId)!;
        int first = -1;
        int second = -1;
        for (int i = 0; i < walls.Count; i++)
        {
            PlanWall wall = walls[i];
            if (wall.From != cornerId && wall.To != cornerId)
            {
                continue;
            }

            if (first < 0)
            {
                first = i;
            }
            else if (second < 0 && MathF.Abs(Cross(normals[first], normals[i])) > SlideShare)
            {
                second = i;
            }
        }

        Vector2 way;
        if (second >= 0)
        {
            way = GetCrossing(normals[first], pushes[first], normals[second], pushes[second]);
        }
        else
        {
            Vector2 slide = GetSlide(storey, walls, cornerId, normals[first]);
            way = slide * pushes[first];
        }

        corners.Add(corner);
        starts.Add(new Vector2(corner.X, corner.Z));
        ways.Add(way);
    }

    // The move that takes a point onto both lines pushed along their normals by their distances.
    private static Vector2 GetCrossing(Vector2 firstNormal, float firstDistance, Vector2 secondNormal, float secondDistance)
    {
        float determinant = Cross(firstNormal, secondNormal);
        float x = ((firstDistance * secondNormal.Y) - (firstNormal.Y * secondDistance)) / determinant;
        float y = ((firstNormal.X * secondDistance) - (firstDistance * secondNormal.X)) / determinant;
        return new Vector2(x, y);
    }

    private static bool HasCorner(List<PlanCorner> corners, int cornerId)
    {
        for (int i = 0; i < corners.Count; i++)
        {
            if (corners[i].Id == cornerId)
            {
                return true;
            }
        }

        return false;
    }

    private static void PlaceCorners(List<PlanCorner> corners, List<Vector2> starts, List<Vector2> ways, float share)
    {
        for (int i = 0; i < corners.Count; i++)
        {
            Vector2 at = starts[i] + (ways[i] * share);
            corners[i].X = at.X;
            corners[i].Z = at.Y;
        }
    }

    /// <summary>
    /// Moves the corner to the point, the walls meeting it following; it stops short where a wall would grow shorter than
    /// <see cref="ShortestWall"/>, the walls would cross or the outside walls would turn inside out.
    /// </summary>
    public static void MoveCorner(PlanStorey storey, int cornerId, Vector2 point, float clearance)
    {
        PlanCorner? corner = storey.FindCorner(cornerId);
        if (corner is null)
        {
            return;
        }

        float area = GetOutlineArea(storey);
        Vector2 start = new Vector2(corner.X, corner.Z);
        corner.X = point.X;
        corner.Z = point.Y;
        if (!IsSound(storey, area))
        {
            float low = 0;
            float high = 1;
            for (int step = 0; step < SoundSteps; step++)
            {
                float middle = (low + high) / 2;
                Vector2 tried = Vector2.Lerp(start, point, middle);
                corner.X = tried.X;
                corner.Z = tried.Y;
                if (IsSound(storey, area))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            Vector2 kept = Vector2.Lerp(start, point, low);
            corner.X = kept.X;
            corner.Z = kept.Y;
        }

        KeepOpenings(storey, clearance);
    }

    /// <summary>Whether every wall is at least <see cref="ShortestWall"/> long and no two walls that share no corner cross or touch.</summary>
    public static bool IsSound(PlanStorey storey)
    {
        int count = storey.Walls.Count;
        for (int i = 0; i < count; i++)
        {
            Vector2 start;
            Vector2 end;
            if (!PlanGeometry.TryGetLine(storey, storey.Walls[i], out start, out end))
            {
                continue;
            }

            if (Vector2.Distance(start, end) < ShortestWall || float.IsNaN(start.X) || float.IsNaN(end.X))
            {
                return false;
            }
        }

        for (int i = 0; i < count; i++)
        {
            PlanWall one = storey.Walls[i];
            Vector2 oneStart;
            Vector2 oneEnd;
            if (!PlanGeometry.TryGetLine(storey, one, out oneStart, out oneEnd))
            {
                continue;
            }

            for (int j = i + 1; j < count; j++)
            {
                PlanWall other = storey.Walls[j];
                if (other.From == one.From || other.From == one.To || other.To == one.From || other.To == one.To)
                {
                    continue;
                }

                Vector2 otherStart;
                Vector2 otherEnd;
                if (PlanGeometry.TryGetLine(storey, other, out otherStart, out otherEnd) && Meet(oneStart, oneEnd, otherStart, otherEnd))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Whether the plan is sound and its outside walls still run round the way they did when their loop had the area.
    private static bool IsSound(PlanStorey storey, float area)
    {
        if (!IsSound(storey))
        {
            return false;
        }

        float now = GetOutlineArea(storey);
        return area == 0 || now * area > 0;
    }

    // Twice the area of the outside walls' loop, above zero when it runs counter-clockwise; 0 when they close no loop.
    private static float GetOutlineArea(PlanStorey storey)
    {
        List<PlanCorner> corners = new List<PlanCorner>();
        List<PlanWall> walls = new List<PlanWall>();
        if (!PlanGeometry.TryGetOutline(storey, corners, walls))
        {
            return 0;
        }

        Span<Vector2> points = stackalloc Vector2[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            points[i] = PlanGeometry.PointOf(corners[i]);
        }

        float area = PlanGeometry.SignedArea(points);
        return area;
    }

    // The way a pushed wall's corner moves for each unit the wall goes along its normal: along the one wall not pushed meeting it
    // there, unless that wall runs nearly along the pushed one; else straight along the normal.
    private static Vector2 GetSlide(PlanStorey storey, List<PlanWall> pushed, int cornerId, Vector2 normal)
    {
        PlanWall? only = null;
        int meeting = 0;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if (pushed.Contains(wall) || (wall.From != cornerId && wall.To != cornerId))
            {
                continue;
            }

            only = wall;
            meeting++;
        }

        PlanCorner? corner = storey.FindCorner(cornerId);
        if (meeting != 1 || only is null || corner is null)
        {
            return normal;
        }

        int farId = only.To;
        if (farId == cornerId)
        {
            farId = only.From;
        }

        PlanCorner? far = storey.FindCorner(farId);
        if (far is null)
        {
            return normal;
        }

        Vector2 here = new Vector2(corner.X, corner.Z);
        Vector2 there = new Vector2(far.X, far.Z);
        if (Vector2.DistanceSquared(here, there) < Tiny)
        {
            return normal;
        }

        Vector2 way = Vector2.Normalize(there - here);
        float share = Vector2.Dot(way, normal);
        if (MathF.Abs(share) < SlideShare)
        {
            return normal;
        }

        return way / share;
    }

    // Whether two segments cross or touch.
    private static bool Meet(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float abC = Cross(b - a, c - a);
        float abD = Cross(b - a, d - a);
        float cdA = Cross(d - c, a - c);
        float cdB = Cross(d - c, b - c);
        if (((abC > Tiny && abD < -Tiny) || (abC < -Tiny && abD > Tiny)) && ((cdA > Tiny && cdB < -Tiny) || (cdA < -Tiny && cdB > Tiny)))
        {
            return true;
        }

        float reach = ShortestWall / 2;
        float distance;
        Project(a, b, c, out distance);
        if (distance < reach)
        {
            return true;
        }

        Project(a, b, d, out distance);
        if (distance < reach)
        {
            return true;
        }

        Project(c, d, a, out distance);
        if (distance < reach)
        {
            return true;
        }

        Project(c, d, b, out distance);
        return distance < reach;
    }

    private static float Cross(Vector2 one, Vector2 other)
    {
        return (one.X * other.Y) - (one.Y * other.X);
    }

    /// <summary>
    /// Splits the wall at the distance along it with a new corner: two walls of its kind, an arc's halves bent on the same circle, and
    /// each opening on the half it stands on. The new corner's id; -1 when the point is at an end.
    /// </summary>
    public static int SplitWall(PlanStorey storey, int wallId, float along)
    {
        PlanWall? wall = storey.FindWall(wallId);
        List<Vector2> path = new List<Vector2>();
        if (wall is null || !PlanGeometry.TryGetPath(storey, wall, path))
        {
            return -1;
        }

        float length = PlanGeometry.GetLength(path);
        if (along <= Join || along >= length - Join)
        {
            return -1;
        }

        Vector2 way;
        Vector2 point = PlanGeometry.GetAlong(path, along, out way);
        Vector2 start = path[0];
        Vector2 end = path[path.Count - 1];
        PlanCorner corner = new PlanCorner(NextId(storey), point.X, point.Y);
        storey.Corners.Add(corner);
        PlanWall second = new PlanWall(NextId(storey), corner.Id, wall.To, wall.Outside);
        second.Thickness = wall.Thickness;
        second.Height = wall.Height;
        second.Segments = wall.Segments;
        wall.To = corner.Id;
        float bulge = wall.Bulge;
        if (wall.IsArc)
        {
            float halfChord = Vector2.Distance(start, end) / 2;
            float reach = MathF.Abs(bulge);
            float radius = ((halfChord * halfChord) + (reach * reach)) / (2 * reach);
            float sign = MathF.Sign(bulge);
            float firstChord = Vector2.Distance(start, point);
            float secondChord = Vector2.Distance(point, end);
            wall.Bulge = GetSagitta(radius, firstChord) * sign;
            second.Bulge = GetSagitta(radius, secondChord) * sign;
        }

        storey.Walls.Add(second);
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            if (opening.Wall == wall.Id && opening.Along > along)
            {
                opening.Wall = second.Id;
                opening.Along -= along;
            }
        }

        return corner.Id;
    }

    /// <summary>
    /// Leaves one wall wherever straight walls lie along one line over the same stretch, as a wall drawn along another leaves two:
    /// each is split at the other's corners, corners on one point become one, and of two walls joining the same corners the one
    /// with openings, else the outside one, else the older is kept, the other's openings moved onto it. A wall left with no length
    /// goes, its openings added to <paramref name="freed"/>. Whether anything changed.
    /// </summary>
    public static bool MergeOverlaps(PlanStorey storey, List<PlanOpening> freed)
    {
        bool changed = false;
        for (int merge = 0; merge < MostMerges; merge++)
        {
            if (!MergeOne(storey, freed))
            {
                break;
            }

            changed = true;
        }

        if (changed)
        {
            RemoveLoneCorners(storey, -1);
            SyncRooms(storey);
        }

        return changed;
    }

    // One merge of two straight walls lying over the same stretch of one line; false when no two do.
    private static bool MergeOne(PlanStorey storey, List<PlanOpening> freed)
    {
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall first = storey.Walls[i];
            for (int j = i + 1; j < storey.Walls.Count; j++)
            {
                PlanWall second = storey.Walls[j];
                if (first.IsArc || second.IsArc || !IsAlongOneLine(storey, first, second))
                {
                    continue;
                }

                if (WeldEnds(storey, first, second, freed))
                {
                    return true;
                }

                if (SplitAtEnds(storey, first, second) || SplitAtEnds(storey, second, first))
                {
                    return true;
                }

                if (JoinsSameCorners(first, second))
                {
                    DropTwin(storey, first, second);
                    return true;
                }
            }
        }

        return false;
    }

    // Whether the two straight walls lie on one line and share more than a touch of it.
    private static bool IsAlongOneLine(PlanStorey storey, PlanWall first, PlanWall second)
    {
        Vector2 a = PointAt(storey, first.From);
        Vector2 b = PointAt(storey, first.To);
        Vector2 c = PointAt(storey, second.From);
        Vector2 d = PointAt(storey, second.To);
        float length = Vector2.Distance(a, b);
        if (length < Tiny || DistanceToLine(a, b, c) > Overlap || DistanceToLine(a, b, d) > Overlap)
        {
            return false;
        }

        Vector2 way = (b - a) / length;
        float atC = Vector2.Dot(c - a, way);
        float atD = Vector2.Dot(d - a, way);
        float low = Math.Max(Math.Min(atC, atD), 0);
        float high = Math.Min(Math.Max(atC, atD), length);
        return high - low > Overlap;
    }

    // How far the point lies from the endless line through a and b.
    private static float DistanceToLine(Vector2 a, Vector2 b, Vector2 point)
    {
        Vector2 line = b - a;
        float length = line.Length();
        Vector2 toPoint = point - a;
        float across = Cross(line, toPoint);
        return MathF.Abs(across) / length;
    }

    // Makes an end of the second wall that lies on an end of the first, under another corner, that corner.
    private static bool WeldEnds(PlanStorey storey, PlanWall first, PlanWall second, List<PlanOpening> freed)
    {
        int[] ends = new int[] { first.From, first.To };
        int[] others = new int[] { second.From, second.To };
        for (int e = 0; e < ends.Length; e++)
        {
            Vector2 end = PointAt(storey, ends[e]);
            for (int o = 0; o < others.Length; o++)
            {
                if (others[o] == ends[e])
                {
                    continue;
                }

                Vector2 other = PointAt(storey, others[o]);
                if (Vector2.Distance(end, other) <= Overlap)
                {
                    WeldCorner(storey, others[o], ends[e], freed);
                    return true;
                }
            }
        }

        return false;
    }

    // Splits the first wall at each corner of the second that lies inside it, the split's corner being that corner.
    private static bool SplitAtEnds(PlanStorey storey, PlanWall first, PlanWall second)
    {
        Vector2 a = PointAt(storey, first.From);
        Vector2 b = PointAt(storey, first.To);
        float length = Vector2.Distance(a, b);
        int[] others = new int[] { second.From, second.To };
        for (int o = 0; o < others.Length; o++)
        {
            int cornerId = others[o];
            if (cornerId == first.From || cornerId == first.To)
            {
                continue;
            }

            Vector2 point = PointAt(storey, cornerId);
            float distance;
            float along = Project(a, b, point, out distance);
            if (along <= Overlap || along >= length - Overlap)
            {
                continue;
            }

            int split = SplitWall(storey, first.Id, along);
            if (split < 0)
            {
                continue;
            }

            List<PlanOpening> none = new List<PlanOpening>();
            WeldCorner(storey, split, cornerId, none);
            return true;
        }

        return false;
    }

    // Where the corner stands on the floor.
    private static Vector2 PointAt(PlanStorey storey, int cornerId)
    {
        PlanCorner corner = storey.FindCorner(cornerId)!;
        return PlanGeometry.PointOf(corner);
    }

    private static bool JoinsSameCorners(PlanWall first, PlanWall second)
    {
        bool same = first.From == second.From && first.To == second.To;
        bool reversed = first.From == second.To && first.To == second.From;
        return same || reversed;
    }

    // Keeps one of two walls joining the same corners (the one with openings, else the outside one, else the first), its twin's
    // openings moved onto it, measured from its own start and opening to the same side as before.
    private static void DropTwin(PlanStorey storey, PlanWall first, PlanWall second)
    {
        int firstOpenings = CountOpenings(storey, first.Id);
        int secondOpenings = CountOpenings(storey, second.Id);
        PlanWall kept = first;
        PlanWall dropped = second;
        if (secondOpenings > firstOpenings || (secondOpenings == firstOpenings && second.Outside && !first.Outside))
        {
            kept = second;
            dropped = first;
        }

        bool reversed = kept.From != dropped.From;
        float length = GetLength(storey, kept);
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            if (opening.Wall != dropped.Id)
            {
                continue;
            }

            opening.Wall = kept.Id;
            if (reversed)
            {
                opening.Along = length - opening.Along;
                if (opening.Door is not null)
                {
                    opening.Door.Outward = !opening.Door.Outward;
                }
            }
        }

        kept.Outside = kept.Outside || dropped.Outside;
        kept.Thickness = Math.Max(kept.Thickness, dropped.Thickness);
        storey.Walls.Remove(dropped);
    }

    private static int CountOpenings(PlanStorey storey, int wallId)
    {
        int count = 0;
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            if (storey.Openings[i].Wall == wallId)
            {
                count++;
            }
        }

        return count;
    }

    // Moves every wall end at one corner to another and takes the first out; a wall left joining a corner to itself goes.
    private static void WeldCorner(PlanStorey storey, int from, int into, List<PlanOpening> freed)
    {
        for (int i = storey.Walls.Count - 1; i >= 0; i--)
        {
            PlanWall wall = storey.Walls[i];
            if (wall.From == from)
            {
                wall.From = into;
            }

            if (wall.To == from)
            {
                wall.To = into;
            }

            if (wall.From == wall.To)
            {
                storey.Walls.RemoveAt(i);
                RemoveOpeningsOf(storey, wall.Id, freed);
            }
        }

        PlanCorner? corner = storey.FindCorner(from);
        if (corner is not null)
        {
            storey.Corners.Remove(corner);
        }
    }

    // How far the middle of a chord of a circle stands off it.
    private static float GetSagitta(float radius, float chord)
    {
        float half = chord / 2;
        float inside = Math.Max((radius * radius) - (half * half), 0);
        return radius - MathF.Sqrt(inside);
    }

    /// <summary>
    /// Draws a rectangular room between two opposite corners: four inside walls that join the walls they meet, and a room of the name
    /// in it in place of the rooms it closes in. False when it is narrower than two joins either way.
    /// </summary>
    public static bool AddRoom(PlanStorey storey, Vector2 first, Vector2 second, string name)
    {
        Vector2 low = Vector2.Min(first, second);
        Vector2 high = Vector2.Max(first, second);
        if (high.X - low.X < 2 * Join || high.Y - low.Y < 2 * Join)
        {
            return false;
        }

        Vector2[] corners = new Vector2[4];
        corners[0] = low;
        corners[1] = new Vector2(high.X, low.Y);
        corners[2] = high;
        corners[3] = new Vector2(low.X, high.Y);
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 next = corners[(i + 1) % corners.Length];
            AddWall(storey, corners[i], next, false);
        }

        for (int i = storey.Rooms.Count - 1; i >= 0; i--)
        {
            Vector2 at = new Vector2(storey.Rooms[i].X, storey.Rooms[i].Z);
            if (PlanGeometry.Contains(corners, at))
            {
                storey.Rooms.RemoveAt(i);
            }
        }

        Vector2 middle = (low + high) / 2;
        storey.Rooms.Add(new PlanRoom(name, middle.X, middle.Y));
        SyncRooms(storey);
        return true;
    }

    /// <summary>The name of the next room: Room 1, Room 2, the first no room of the storey has.</summary>
    public static string NextRoomName(PlanStorey storey)
    {
        List<PlanRoom> none = new List<PlanRoom>();
        return NextRoomName(storey, none);
    }

    /// <summary>Stands a pillar at the point; its id.</summary>
    public static int AddPillar(PlanStorey storey, Vector2 point, float size, bool round)
    {
        PlanPillar pillar = new PlanPillar(NextId(storey), point.X, point.Y);
        pillar.Size = Math.Max(size, PlanPillar.MinimumSize);
        pillar.Round = round;
        storey.Pillars.Add(pillar);
        return pillar.Id;
    }

    /// <summary>The pillar whose foot holds the point, or the nearest within <paramref name="radius"/> of it; null for none.</summary>
    public static PlanPillar? FindPillar(PlanStorey storey, Vector2 point, float radius)
    {
        PlanPillar? best = null;
        float nearest = float.MaxValue;
        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            Vector2 at = new Vector2(pillar.X, pillar.Z);
            float distance = Vector2.Distance(at, point) - (pillar.Size / 2);
            if (distance <= radius && distance < nearest)
            {
                nearest = distance;
                best = pillar;
            }
        }

        return best;
    }

    /// <summary>
    /// Draws a wall from one point to another: each end joins a corner or a wall near it (a wall is split there), and the new wall is
    /// split where it crosses other straight walls, so rooms close. The ids of the walls drawn, start first.
    /// </summary>
    public static List<int> AddWall(PlanStorey storey, Vector2 from, Vector2 to, bool outside)
    {
        List<int> walls = new List<int>();
        if (Vector2.Distance(from, to) < Join)
        {
            return walls;
        }

        int start = JoinPoint(storey, from);
        int end = JoinPoint(storey, to);
        if (start == end)
        {
            return walls;
        }

        Vector2 a = PlanGeometry.PointOf(storey.FindCorner(start)!);
        Vector2 b = PlanGeometry.PointOf(storey.FindCorner(end)!);
        List<float> crossingsAt = new List<float>();
        List<int> crossingCorners = new List<int>();
        PlanWall[] others = storey.Walls.ToArray();
        for (int i = 0; i < others.Length; i++)
        {
            PlanWall other = others[i];
            if (other.IsArc || other.From == start || other.To == start || other.From == end || other.To == end)
            {
                continue;
            }

            Vector2 c = PlanGeometry.PointOf(storey.FindCorner(other.From)!);
            Vector2 d = PlanGeometry.PointOf(storey.FindCorner(other.To)!);
            Vector2 hit;
            float t;
            if (!Cross(a, b, c, d, out hit, out t))
            {
                continue;
            }

            float along = Vector2.Distance(c, hit);
            int corner = SplitWall(storey, other.Id, along);
            if (corner < 0)
            {
                continue;
            }

            int at = 0;
            while (at < crossingsAt.Count && crossingsAt[at] < t)
            {
                at++;
            }

            crossingsAt.Insert(at, t);
            crossingCorners.Insert(at, corner);
        }

        List<int> chain = new List<int>();
        chain.Add(start);
        chain.AddRange(crossingCorners);
        chain.Add(end);
        for (int i = 1; i < chain.Count; i++)
        {
            if (chain[i - 1] == chain[i] || HasWall(storey, chain[i - 1], chain[i]))
            {
                continue;
            }

            PlanWall wall = new PlanWall(NextId(storey), chain[i - 1], chain[i], outside);
            storey.Walls.Add(wall);
            walls.Add(wall.Id);
        }

        SyncRooms(storey);
        return walls;
    }

    /// <summary>
    /// Takes the wall out with its openings; corners left with no wall go too, and at each of its ends two straight walls left on one
    /// line with the same build become one again. The fittings of the openings taken out are added to <paramref name="freed"/>.
    /// </summary>
    public static void RemoveWall(PlanStorey storey, int wallId, List<PlanOpening> freed)
    {
        List<int> walls = new List<int>();
        walls.Add(wallId);
        RemoveWalls(storey, walls, freed);
    }

    /// <summary>Takes the walls out as <see cref="RemoveWall"/> does one, all before any two left at their ends are joined.</summary>
    public static void RemoveWalls(PlanStorey storey, IReadOnlyList<int> wallIds, List<PlanOpening> freed)
    {
        List<PlanWall> removed = new List<PlanWall>();
        for (int i = 0; i < wallIds.Count; i++)
        {
            PlanWall? wall = storey.FindWall(wallIds[i]);
            if (wall is null)
            {
                continue;
            }

            storey.Walls.Remove(wall);
            RemoveOpeningsOf(storey, wall.Id, freed);
            removed.Add(wall);
        }

        if (removed.Count == 0)
        {
            return;
        }

        RemoveLoneCorners(storey, -1);
        for (int i = 0; i < removed.Count; i++)
        {
            JoinStraightAt(storey, removed[i].From);
            JoinStraightAt(storey, removed[i].To);
        }

        SyncRooms(storey);
    }

    // Where exactly two straight walls of the same thickness and height meet at the corner and run on along one line, the first runs
    // over the second's stretch and the corner goes; the second's openings move onto it at the same spots, opening to the same side.
    private static void JoinStraightAt(PlanStorey storey, int cornerId)
    {
        List<PlanWall> walls = GetWallsAt(storey, cornerId);
        if (walls.Count != 2)
        {
            return;
        }

        PlanWall first = walls[0];
        PlanWall second = walls[1];
        bool sameBuild = MathF.Abs(first.Thickness - second.Thickness) < Tiny && MathF.Abs(first.Height - second.Height) < Tiny;
        if (first.IsArc || second.IsArc || !sameBuild)
        {
            return;
        }

        int firstFar = first.From;
        if (first.From == cornerId)
        {
            firstFar = first.To;
        }

        int secondFar = second.From;
        if (second.From == cornerId)
        {
            secondFar = second.To;
        }

        Vector2 a = PointAt(storey, firstFar);
        Vector2 b = PointAt(storey, secondFar);
        Vector2 corner = PointAt(storey, cornerId);
        float length = Vector2.Distance(a, b);
        if (firstFar == secondFar || length < Tiny || DistanceToLine(a, b, corner) > Overlap)
        {
            return;
        }

        Vector2 way = (b - a) / length;
        float atCorner = Vector2.Dot(corner - a, way);
        if (atCorner <= Tiny || atCorner >= length - Tiny)
        {
            return;
        }

        float firstLength = GetLength(storey, first);
        float secondLength = GetLength(storey, second);
        bool runsToCorner = first.To == cornerId;
        bool reversed = (second.To == cornerId) == runsToCorner;
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            if (opening.Wall == first.Id)
            {
                if (!runsToCorner)
                {
                    opening.Along += secondLength;
                }

                continue;
            }

            if (opening.Wall != second.Id)
            {
                continue;
            }

            opening.Wall = first.Id;
            if (reversed)
            {
                opening.Along = secondLength - opening.Along;
                if (opening.Door is not null)
                {
                    opening.Door.Outward = !opening.Door.Outward;
                }
            }

            if (runsToCorner)
            {
                opening.Along += firstLength;
            }
        }

        if (runsToCorner)
        {
            first.To = secondFar;
        }
        else
        {
            first.From = secondFar;
        }

        first.Outside = first.Outside || second.Outside;
        storey.Walls.Remove(second);
        RemoveLoneCorners(storey, cornerId);
    }

    /// <summary>
    /// Takes the corner out: where two walls meet there they become one straight wall from end to end, keeping the first's openings;
    /// otherwise every wall meeting it goes.
    /// </summary>
    public static void RemoveCorner(PlanStorey storey, int cornerId, List<PlanOpening> freed, float clearance)
    {
        List<PlanWall> walls = GetWallsAt(storey, cornerId);
        if (walls.Count == 2)
        {
            PlanWall first = walls[0];
            PlanWall second = walls[1];
            int far = second.To;
            if (second.To == cornerId)
            {
                far = second.From;
            }

            if (first.From == cornerId)
            {
                first.From = far;
            }
            else
            {
                first.To = far;
            }

            first.Bulge = 0;
            storey.Walls.Remove(second);
            RemoveOpeningsOf(storey, second.Id, freed);
            if (first.From == first.To)
            {
                storey.Walls.Remove(first);
                RemoveOpeningsOf(storey, first.Id, freed);
            }
        }
        else
        {
            for (int i = 0; i < walls.Count; i++)
            {
                storey.Walls.Remove(walls[i]);
                RemoveOpeningsOf(storey, walls[i].Id, freed);
            }
        }

        RemoveLoneCorners(storey, cornerId);
        KeepOpenings(storey, clearance);
        SyncRooms(storey);
    }

    /// <summary>The walls that start or end at the corner.</summary>
    public static List<PlanWall> GetWallsAt(PlanStorey storey, int cornerId)
    {
        List<PlanWall> found = new List<PlanWall>();
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if (wall.From == cornerId || wall.To == cornerId)
            {
                found.Add(wall);
            }
        }

        return found;
    }

    /// <summary>Adds an opening of the look through the wall, centred at the distance along it and held clear of the wall's ends; its id.</summary>
    public static int AddOpening(PlanStorey storey, int wallId, float along, PlanOpening look, float clearance)
    {
        PlanOpening opening = new PlanOpening(NextId(storey), wallId, along);
        opening.CopyLook(look);
        storey.Openings.Add(opening);
        KeepOpenings(storey, clearance);
        return opening.Id;
    }

    /// <summary>What keeps the opening from being cut as it is, as the old creator's Fits row told it; empty when it fits.</summary>
    public static string GetMisfit(BuildingPlan plan, PlanStorey storey, PlanOpening opening, float clearance)
    {
        PlanWall? wall = storey.FindWall(opening.Wall);
        if (wall is null)
        {
            return "it is in no wall";
        }

        float length = GetLength(storey, wall);
        float half = opening.Width / 2;
        if (opening.Along - half < clearance - Tiny || opening.Along + half > length - clearance + Tiny)
        {
            return "it is wider than its wall clear of the corners";
        }

        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        float bottom = 0;
        if (opening.Anchor == OpeningAnchorType.Free)
        {
            bottom = opening.Lift;
        }

        if (bottom + opening.Height > wallHeight + Tiny)
        {
            return "it is higher than its wall";
        }

        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening other = storey.Openings[i];
            if (other == opening || other.Wall != opening.Wall)
            {
                continue;
            }

            float apart = MathF.Abs(other.Along - opening.Along);
            if (apart < half + (other.Width / 2) + WallMaker.Margin)
            {
                return "it overlaps opening " + other.Id.ToString(CultureInfo.InvariantCulture);
            }
        }

        return string.Empty;
    }

    /// <summary>Holds every opening on its wall: clear of its ends, and in the middle when the wall is too short for it.</summary>
    public static void KeepOpenings(PlanStorey storey, float clearance)
    {
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            PlanWall? wall = storey.FindWall(opening.Wall);
            if (wall is null)
            {
                continue;
            }

            float length = GetLength(storey, wall);
            float half = (opening.Width / 2) + clearance;
            if (length <= 2 * half)
            {
                opening.Along = length / 2;
                continue;
            }

            opening.Along = Math.Clamp(opening.Along, half, length - half);
        }
    }

    /// <summary>
    /// Keeps a room for every space the walls close: a space without one gets a new room named in order, a room whose space is gone is
    /// dropped, and a room's point moves inside its space when it fell out.
    /// </summary>
    public static void SyncRooms(PlanStorey storey)
    {
        List<Vector2[]> faces = new List<Vector2[]>();
        RoomFinder finder = new RoomFinder();
        finder.FindFaces(storey, faces);
        List<PlanRoom> rooms = new List<PlanRoom>();
        bool[] taken = new bool[storey.Rooms.Count];
        for (int f = 0; f < faces.Count; f++)
        {
            Vector2[] face = faces[f];
            PlanRoom? found = null;
            for (int r = 0; r < storey.Rooms.Count; r++)
            {
                PlanRoom room = storey.Rooms[r];
                Vector2 point = new Vector2(room.X, room.Z);
                if (!taken[r] && PlanGeometry.Contains(face, point) && IsSmallestAround(faces, f, point))
                {
                    taken[r] = true;
                    found = room;
                    break;
                }
            }

            if (found is null)
            {
                // A room that lost its space to a split takes the first part of it.
                for (int r = 0; r < storey.Rooms.Count && found is null; r++)
                {
                    PlanRoom room = storey.Rooms[r];
                    Vector2 point = new Vector2(room.X, room.Z);
                    if (!taken[r] && PlanGeometry.Contains(face, point))
                    {
                        taken[r] = true;
                        found = room;
                    }
                }
            }

            Vector2 inside = GetInsidePoint(face);
            if (found is null)
            {
                string name = NextRoomName(storey, rooms);
                found = new PlanRoom(name, inside.X, inside.Y);
            }
            else
            {
                Vector2 point = new Vector2(found.X, found.Z);
                if (!PlanGeometry.Contains(face, point) || !IsSmallestAround(faces, f, point))
                {
                    found.X = inside.X;
                    found.Z = inside.Y;
                }
            }

            rooms.Add(found);
        }

        storey.Rooms.Clear();
        storey.Rooms.AddRange(rooms);
    }

    /// <summary>The floor area of the room's space, in square metres; 0 when no walls close it.</summary>
    public static float GetRoomArea(PlanStorey storey, PlanRoom room)
    {
        List<Vector2[]> faces = new List<Vector2[]>();
        RoomFinder finder = new RoomFinder();
        finder.FindFaces(storey, faces);
        Vector2 point = new Vector2(room.X, room.Z);
        float best = 0;
        for (int f = 0; f < faces.Count; f++)
        {
            if (!PlanGeometry.Contains(faces[f], point))
            {
                continue;
            }

            // The signed area is twice the area.
            float area = PlanGeometry.SignedArea(faces[f]) / 2;
            if (best == 0 || area < best)
            {
                best = area;
            }
        }

        return best;
    }

    /// <summary>A point well inside the polygon: its centre when that is inside, else a point just inside its first side.</summary>
    public static Vector2 GetInsidePoint(ReadOnlySpan<Vector2> polygon)
    {
        Vector2 centre = Vector2.Zero;
        for (int i = 0; i < polygon.Length; i++)
        {
            centre += polygon[i];
        }

        centre /= polygon.Length;
        if (PlanGeometry.Contains(polygon, centre))
        {
            return centre;
        }

        Vector2 first = polygon[0];
        Vector2 second = polygon[1];
        Vector2 middle = (first + second) / 2;
        Vector2 side = Vector2.Normalize(second - first);
        float area = PlanGeometry.SignedArea(polygon);
        Vector2 inward = PlanGeometry.Left(side);
        if (area < 0)
        {
            inward = -inward;
        }

        return middle + (inward * 0.3f);
    }

    private static bool IsSmallestAround(List<Vector2[]> faces, int face, Vector2 point)
    {
        float area = PlanGeometry.SignedArea(faces[face]);
        for (int i = 0; i < faces.Count; i++)
        {
            if (i == face || !PlanGeometry.Contains(faces[i], point))
            {
                continue;
            }

            float other = PlanGeometry.SignedArea(faces[i]);
            if (other < area)
            {
                return false;
            }
        }

        return true;
    }

    private static string NextRoomName(PlanStorey storey, List<PlanRoom> rooms)
    {
        for (int number = 1; ; number++)
        {
            string name = "Room " + number.ToString(CultureInfo.InvariantCulture);
            if (!HasRoom(rooms, name) && !HasRoom(storey.Rooms, name))
            {
                return name;
            }
        }
    }

    private static bool HasRoom(List<PlanRoom> rooms, string name)
    {
        for (int i = 0; i < rooms.Count; i++)
        {
            if (string.Equals(rooms[i].Name, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void RemoveOpeningsOf(PlanStorey storey, int wallId, List<PlanOpening> freed)
    {
        for (int i = storey.Openings.Count - 1; i >= 0; i--)
        {
            if (storey.Openings[i].Wall == wallId)
            {
                freed.Add(storey.Openings[i]);
                storey.Openings.RemoveAt(i);
            }
        }
    }

    private static void RemoveLoneCorners(PlanStorey storey, int also)
    {
        for (int i = storey.Corners.Count - 1; i >= 0; i--)
        {
            int id = storey.Corners[i].Id;
            if (id == also || GetWallsAt(storey, id).Count == 0)
            {
                storey.Corners.RemoveAt(i);
            }
        }
    }

    // A corner at the point: one near it, a split of a wall near it, or a new one.
    private static int JoinPoint(PlanStorey storey, Vector2 point)
    {
        PlanCorner? corner = FindCorner(storey, point, Join);
        if (corner is not null)
        {
            return corner.Id;
        }

        float along;
        PlanWall? wall = FindWall(storey, point, Join, out along);
        if (wall is not null)
        {
            int split = SplitWall(storey, wall.Id, along);
            if (split >= 0)
            {
                return split;
            }
        }

        PlanCorner added = new PlanCorner(NextId(storey), point.X, point.Y);
        storey.Corners.Add(added);
        return added.Id;
    }

    private static bool HasWall(PlanStorey storey, int first, int second)
    {
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if ((wall.From == first && wall.To == second) || (wall.From == second && wall.To == first))
            {
                return true;
            }
        }

        return false;
    }

    // Where segment a-b crosses segment c-d inside both (not at their ends), with how far along a-b.
    private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 point, out float t)
    {
        point = Vector2.Zero;
        t = 0;
        Vector2 r = b - a;
        Vector2 s = d - c;
        float denominator = PlanGeometry.Cross(r, s);
        if (MathF.Abs(denominator) < Tiny)
        {
            return false;
        }

        Vector2 toC = c - a;
        t = PlanGeometry.Cross(toC, s) / denominator;
        float u = PlanGeometry.Cross(toC, r) / denominator;
        float margin = 0.01f;
        if (t <= margin || t >= 1 - margin || u <= margin || u >= 1 - margin)
        {
            return false;
        }

        point = a + (r * t);
        return true;
    }
}

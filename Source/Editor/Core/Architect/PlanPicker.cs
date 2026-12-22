using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// Picks a storey's walls, openings, pillars and rooms with a ray in the building's own space, from the plan alone: each wall is a box
/// along each piece of its centre line, an opening is the hole in its wall the ray meets, a pillar is its box, and a room is the floor
/// of the space the ray comes down in.
/// </summary>
public static class PlanPicker
{
    /// <summary>The nearest wall or opening the ray meets, else the room whose floor it meets; none for nothing.</summary>
    public static PlanPick Pick(BuildingPlan plan, PlanStorey storey, in Ray ray)
    {
        PlanPick best = PlanPick.None;
        best.Distance = float.MaxValue;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            float distance;
            float along;
            float height;
            if (!HitWall(plan, storey, wall, in ray, out distance, out along, out height) || distance >= best.Distance)
            {
                continue;
            }

            best.Type = PlanPartType.Wall;
            best.Id = wall.Id;
            best.Distance = distance;
            best.Along = along;
            best.Height = height;
            Vector3 travelled = ray.Direction * distance;
            best.Point = ray.Origin + travelled;
        }

        if (best.Type == PlanPartType.Wall)
        {
            int opening = FindOpening(storey, best.Id, best.Along, best.Height);
            if (opening >= 0)
            {
                best.Type = PlanPartType.Opening;
                best.Id = opening;
            }
        }

        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            float distance;
            if (!HitPillar(storey, pillar, in ray, out distance) || distance >= best.Distance)
            {
                continue;
            }

            best.Type = PlanPartType.Pillar;
            best.Id = pillar.Id;
            best.Distance = distance;
            best.Along = 0;
            Vector3 travelled = ray.Direction * distance;
            best.Point = ray.Origin + travelled;
            best.Height = best.Point.Y - storey.Level;
        }

        if (best.Type != PlanPartType.None)
        {
            return best;
        }

        Vector3 floor;
        if (!TryGetFloorPoint(in ray, storey.Level, out floor))
        {
            return PlanPick.None;
        }

        Vector2 point = new Vector2(floor.X, floor.Z);
        PlanRoom? room = FindRoom(storey, point);
        if (room is null)
        {
            return PlanPick.None;
        }

        best.Type = PlanPartType.Room;
        best.Id = storey.Rooms.IndexOf(room);
        best.Point = floor;
        best.Distance = Vector3.Distance(ray.Origin, floor);
        return best;
    }

    /// <summary>The opening of the wall around the point along it and up from the floor, or -1.</summary>
    public static int FindOpening(PlanStorey storey, int wallId, float along, float height)
    {
        PlanWall? wall = storey.FindWall(wallId);
        if (wall is null)
        {
            return -1;
        }

        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            if (opening.Wall != wallId)
            {
                continue;
            }

            OpeningShape shape = WallMaker.Resolve(opening, opening.Width, opening.Height, opening.Corners, wallHeight);
            float half = shape.Width / 2;
            if (along >= shape.Along - half && along <= shape.Along + half && height >= shape.Bottom && height <= shape.Top)
            {
                return opening.Id;
            }
        }

        return -1;
    }

    /// <summary>The room whose space holds the point, the smallest; null for none.</summary>
    public static PlanRoom? FindRoom(PlanStorey storey, Vector2 point)
    {
        List<Vector2[]> faces = new List<Vector2[]>();
        RoomFinder finder = new RoomFinder();
        finder.FindFaces(storey, faces);
        Vector2[]? smallest = null;
        float area = float.MaxValue;
        for (int i = 0; i < faces.Count; i++)
        {
            float faceArea = PlanGeometry.SignedArea(faces[i]);
            if (faceArea < area && PlanGeometry.Contains(faces[i], point))
            {
                area = faceArea;
                smallest = faces[i];
            }
        }

        if (smallest is null)
        {
            return null;
        }

        for (int i = 0; i < storey.Rooms.Count; i++)
        {
            PlanRoom room = storey.Rooms[i];
            Vector2 at = new Vector2(room.X, room.Z);
            if (PlanGeometry.Contains(smallest, at))
            {
                return room;
            }
        }

        return null;
    }

    /// <summary>Where the ray comes down to the height, ahead of it; false when it runs level or away.</summary>
    public static bool TryGetFloorPoint(in Ray ray, float height, out Vector3 point)
    {
        point = Vector3.Zero;
        if (MathF.Abs(ray.Direction.Y) < 1e-6f)
        {
            return false;
        }

        float distance = (height - ray.Origin.Y) / ray.Direction.Y;
        if (distance < 0)
        {
            return false;
        }

        Vector3 travelled = ray.Direction * distance;
        point = ray.Origin + travelled;
        return true;
    }

    /// <summary>Where the ray meets the wall's boxes, one along each piece of its centre line: how far, how far along the wall and how high above the storey's floor.</summary>
    public static bool HitWall(BuildingPlan plan, PlanStorey storey, PlanWall wall, in Ray ray, out float distance, out float along, out float height)
    {
        distance = float.MaxValue;
        along = 0;
        height = 0;
        List<Vector2> path = new List<Vector2>();
        if (!PlanGeometry.TryGetPath(storey, wall, path))
        {
            return false;
        }

        float half = plan.GetThickness(wall) / 2;
        float top = BuildingPlan.GetHeight(storey, wall);
        bool hit = false;
        float walked = 0;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 start = path[i - 1];
            Vector2 end = path[i];
            float length = Vector2.Distance(start, end);
            float pieceDistance;
            float pieceAlong;
            float pieceHeight;
            if (HitBox(storey, start, end, length, half, top, in ray, out pieceDistance, out pieceAlong, out pieceHeight) && pieceDistance < distance)
            {
                hit = true;
                distance = pieceDistance;
                along = walked + pieceAlong;
                height = pieceHeight;
            }

            walked += length;
        }

        return hit;
    }

    // Where the ray meets the box along the line from start to end, as wide as twice the half and as high as the top.
    private static bool HitBox(PlanStorey storey, Vector2 start, Vector2 end, float length, float half, float top, in Ray ray, out float distance,
        out float along, out float height)
    {
        distance = 0;
        along = 0;
        height = 0;
        if (length < 1e-4f)
        {
            return false;
        }

        Vector2 way2 = (end - start) / length;
        Vector3 way = new Vector3(way2.X, 0, way2.Y);
        Vector3 across = new Vector3(-way2.Y, 0, way2.X);
        Vector3 origin = new Vector3(start.X, storey.Level, start.Y);
        Vector3 fromOrigin = ray.Origin - origin;
        float near = 0;
        float far = float.MaxValue;
        float originAlong = Vector3.Dot(fromOrigin, way);
        float directionAlong = Vector3.Dot(ray.Direction, way);
        if (!ClipSlab(originAlong, directionAlong, 0, length, ref near, ref far))
        {
            return false;
        }

        if (!ClipSlab(fromOrigin.Y, ray.Direction.Y, 0, top, ref near, ref far))
        {
            return false;
        }

        float originAcross = Vector3.Dot(fromOrigin, across);
        float directionAcross = Vector3.Dot(ray.Direction, across);
        if (!ClipSlab(originAcross, directionAcross, -half, half, ref near, ref far))
        {
            return false;
        }

        distance = near;
        along = originAlong + (directionAlong * near);
        height = fromOrigin.Y + (ray.Direction.Y * near);
        return true;
    }

    /// <summary>Where the ray meets the pillar's box, standing from the storey's floor to its height; false when it misses.</summary>
    public static bool HitPillar(PlanStorey storey, PlanPillar pillar, in Ray ray, out float distance)
    {
        distance = 0;
        float half = pillar.Size / 2;
        Vector3 fromCentre = ray.Origin - new Vector3(pillar.X, storey.Level, pillar.Z);
        float near = 0;
        float far = float.MaxValue;
        if (!ClipSlab(fromCentre.X, ray.Direction.X, -half, half, ref near, ref far))
        {
            return false;
        }

        if (!ClipSlab(fromCentre.Y, ray.Direction.Y, 0, storey.Height, ref near, ref far))
        {
            return false;
        }

        if (!ClipSlab(fromCentre.Z, ray.Direction.Z, -half, half, ref near, ref far))
        {
            return false;
        }

        distance = near;
        return true;
    }

    private static bool ClipSlab(float origin, float direction, float min, float max, ref float near, ref float far)
    {
        if (MathF.Abs(direction) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        float first = (min - origin) / direction;
        float second = (max - origin) / direction;
        if (first > second)
        {
            float swap = first;
            first = second;
            second = swap;
        }

        near = MathF.Max(near, first);
        far = MathF.Min(far, second);
        return near <= far;
    }
}

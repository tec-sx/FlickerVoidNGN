using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Core.Architect;

/// <summary>Changes of a plan's storeys: one added over another or under them all, copied, taken out, and which of them the next covers.</summary>
public static class PlanStoreys
{
    public const float CellarHeight = 2.7f;

    /// <summary>Puts a storey of the same outside walls and one room over the storey at the place, its roofs moved up to it; the new one's place.</summary>
    public static int AddAbove(BuildingPlan plan, int index)
    {
        PlanStorey under = plan.Storeys[index];
        PlanStorey added = CopyOutside(plan, under);
        added.Height = under.Height;
        MoveRoofs(plan, under.Id, added.Id);
        plan.Storeys.Insert(index + 1, added);
        plan.Stack();
        return index + 1;
    }

    /// <summary>Puts a storey of the lowest one's outside walls under it; nothing over it moves. Its place, 0.</summary>
    public static int AddCellar(BuildingPlan plan)
    {
        PlanStorey over = plan.Storeys[0];
        PlanStorey added = CopyOutside(plan, over);
        added.Height = CellarHeight;
        added.Level = over.Level - CellarHeight - plan.Floor;
        plan.Storeys.Insert(0, added);
        return 0;
    }

    /// <summary>Puts a storey read from another copy of the plan over the one at the place as its own, without its stairs when nothing stands over it.</summary>
    public static int AddCopy(BuildingPlan plan, int index, PlanStorey copy)
    {
        PlanStorey under = plan.Storeys[index];
        copy.Id = NextStoreyId(plan);
        copy.Name = string.Empty;
        if (index + 1 == plan.Storeys.Count)
        {
            copy.Stairs.Clear();
        }

        MoveRoofs(plan, under.Id, copy.Id);
        plan.Storeys.Insert(index + 1, copy);
        plan.Stack();
        return index + 1;
    }

    /// <summary>Takes the storey at the place out, its roofs moved to the one under it; the lowest left keeps the ground at its height.</summary>
    public static void Remove(BuildingPlan plan, int index)
    {
        int gone = plan.Storeys[index].Id;
        float level = plan.Storeys[index].Level;
        plan.Storeys.RemoveAt(index);
        int heir = Math.Max(index - 1, 0);
        MoveRoofs(plan, gone, plan.Storeys[heir].Id);
        LeaveStop(plan, gone, index);
        if (index == 0 && level >= -0.01f)
        {
            plan.Storeys[0].Level = level;
        }

        plan.Stack();
        KeepOneRoof(plan, plan.Storeys[heir].Id);
    }

    /// <summary>Whether the storey over the one at the place stands on all of it, so no roof is seen on it.</summary>
    public static bool IsCovered(BuildingPlan plan, int index)
    {
        if (index + 1 >= plan.Storeys.Count)
        {
            return false;
        }

        List<Vector2[]> outlines = new List<Vector2[]>();
        FindOutlines(plan, index + 1, outlines);
        List<PlanCorner> corners = plan.Storeys[index].Corners;
        for (int i = 0; i < corners.Count; i++)
        {
            Vector2 at = PlanGeometry.PointOf(corners[i]);
            bool inside = false;
            for (int o = 0; o < outlines.Count && !inside; o++)
            {
                inside = PlanGeometry.Contains(outlines[o], at);
            }

            if (!inside)
            {
                return false;
            }
        }

        return corners.Count > 0;
    }

    /// <summary>The outlines of the storey's floors, its outside walls in them; none for a place with no storey.</summary>
    public static void FindOutlines(BuildingPlan plan, int index, List<Vector2[]> outlines)
    {
        outlines.Clear();
        if (index >= plan.Storeys.Count)
        {
            return;
        }

        List<RoomArea> areas = new List<RoomArea>();
        RoomFinder finder = new RoomFinder();
        finder.FindAreas(plan.Storeys[index], areas);
        for (int i = 0; i < areas.Count; i++)
        {
            Vector2[] outline = SlabMaker.Grow(plan, areas[i]);
            outlines.Add(outline);
        }
    }

    /// <summary>The roof over the storey, or null.</summary>
    public static PlanRoof? FindRoofOver(BuildingPlan plan, int storey)
    {
        for (int i = 0; i < plan.Roofs.Count; i++)
        {
            if (plan.Roofs[i].Storey == storey)
            {
                return plan.Roofs[i];
            }
        }

        return null;
    }

    public static int NextRoofId(BuildingPlan plan)
    {
        int highest = 0;
        for (int i = 0; i < plan.Roofs.Count; i++)
        {
            highest = Math.Max(highest, plan.Roofs[i].Id);
        }

        return highest + 1;
    }

    public static int NextElevatorId(BuildingPlan plan)
    {
        int highest = 0;
        for (int i = 0; i < plan.Elevators.Count; i++)
        {
            highest = Math.Max(highest, plan.Elevators[i].Id);
        }

        return highest + 1;
    }

    /// <summary>Gives the elevator the stops at the places, two or more from the lowest; it passes the storeys between them, and rests where it did when it still stops there.</summary>
    public static void SetStops(BuildingPlan plan, PlanElevator elevator, List<int> places)
    {
        int first = places[0];
        int last = places[places.Count - 1];
        elevator.From = plan.Storeys[first].Id;
        elevator.To = plan.Storeys[last].Id;
        elevator.Skips.Clear();
        bool rests = false;
        for (int i = first; i <= last; i++)
        {
            int storey = plan.Storeys[i].Id;
            if (!places.Contains(i))
            {
                elevator.Skips.Add(storey);
            }
            else if (elevator.Rests == storey)
            {
                rests = true;
            }
        }

        if (!rests)
        {
            elevator.Rests = elevator.From;
        }
    }

    // The storey that stood at the place is gone: elevators end at the next one they passed, and one left with a single stop goes.
    private static void LeaveStop(BuildingPlan plan, int gone, int index)
    {
        for (int i = plan.Elevators.Count - 1; i >= 0; i--)
        {
            PlanElevator elevator = plan.Elevators[i];
            elevator.Skips.Remove(gone);
            int from = plan.IndexOf(elevator.From);
            int to = plan.IndexOf(elevator.To);
            if (elevator.From == gone)
            {
                from = index;
            }

            if (elevator.To == gone)
            {
                to = index - 1;
            }

            List<int> places = new List<int>();
            for (int s = Math.Max(from, 0); s <= to && s < plan.Storeys.Count; s++)
            {
                if (!elevator.Skips.Contains(plan.Storeys[s].Id))
                {
                    places.Add(s);
                }
            }

            if (places.Count < 2)
            {
                plan.Elevators.RemoveAt(i);
                continue;
            }

            SetStops(plan, elevator, places);
        }
    }

    private static int NextStoreyId(BuildingPlan plan)
    {
        int highest = 0;
        for (int i = 0; i < plan.Storeys.Count; i++)
        {
            highest = Math.Max(highest, plan.Storeys[i].Id);
        }

        return highest + 1;
    }

    private static PlanStorey CopyOutside(BuildingPlan plan, PlanStorey from)
    {
        PlanStorey made = new PlanStorey();
        made.Id = NextStoreyId(plan);
        for (int i = 0; i < from.Walls.Count; i++)
        {
            PlanWall wall = from.Walls[i];
            if (!wall.Outside)
            {
                continue;
            }

            CopyCorner(from, wall.From, made);
            CopyCorner(from, wall.To, made);
            PlanWall copy = new PlanWall(wall.Id, wall.From, wall.To, true);
            copy.Thickness = wall.Thickness;
            copy.Bulge = wall.Bulge;
            copy.Segments = wall.Segments;
            made.Walls.Add(copy);
        }

        List<PlanCorner> corners = new List<PlanCorner>();
        List<PlanWall> walls = new List<PlanWall>();
        if (PlanGeometry.TryGetOutline(made, corners, walls))
        {
            Vector2[] points = new Vector2[corners.Count];
            for (int i = 0; i < corners.Count; i++)
            {
                points[i] = PlanGeometry.PointOf(corners[i]);
            }

            Vector2 inside = PlanEdits.GetInsidePoint(points);
            PlanRoom room = new PlanRoom("Room", inside.X, inside.Y);
            made.Rooms.Add(room);
        }

        return made;
    }

    private static void CopyCorner(PlanStorey from, int id, PlanStorey into)
    {
        PlanCorner? corner = from.FindCorner(id);
        if (corner is not null && into.FindCorner(id) is null)
        {
            PlanCorner copy = new PlanCorner(id, corner.X, corner.Z);
            into.Corners.Add(copy);
        }
    }

    private static void MoveRoofs(BuildingPlan plan, int from, int to)
    {
        for (int i = 0; i < plan.Roofs.Count; i++)
        {
            if (plan.Roofs[i].Storey == from)
            {
                plan.Roofs[i].Storey = to;
            }
        }
    }

    // Two roofs over one whole storey would lie in each other.
    private static void KeepOneRoof(BuildingPlan plan, int storey)
    {
        bool found = false;
        for (int i = plan.Roofs.Count - 1; i >= 0; i--)
        {
            if (plan.Roofs[i].Storey != storey || plan.Roofs[i].Over.Length > 0)
            {
                continue;
            }

            if (found)
            {
                plan.Roofs.RemoveAt(i);
            }

            found = true;
        }
    }
}

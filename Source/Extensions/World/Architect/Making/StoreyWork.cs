using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// What is worked out of a storey before its parts are made, kept between buildings: the areas its walls close, their slabs' outlines,
/// the stairs that start on it as laid, and what is cut out of its floor and its ceiling, with the cuts a railing stands round and the
/// lines it leaves open.
/// </summary>
public sealed class StoreyWork
{
    public readonly List<RoomArea> Areas = new List<RoomArea>();

    /// <summary>Each area's slab outline, its outside walls' thickness in it.</summary>
    public readonly List<Vector2[]> Outlines = new List<Vector2[]>();

    public readonly List<StairsLayout> Stairs = new List<StairsLayout>();
    public readonly List<Vector2[]> FloorCuts = new List<Vector2[]>();
    public readonly List<Vector2[]> RailedCuts = new List<Vector2[]>();

    /// <summary>Pairs of points: the bounds of what stays open in its floor, free holes and stairs', no shaft's.</summary>
    public readonly List<Vector2> Holes = new List<Vector2>();

    public readonly List<Vector2[]> CeilingCuts = new List<Vector2[]>();

    /// <summary>Pairs of points: the lines of its floor's edge one steps over, from a stair or a lift.</summary>
    public readonly List<Vector2> Gaps = new List<Vector2>();

    private readonly List<StairsLayout> _spare = new List<StairsLayout>();

    public void Begin(BuildingPlan plan, PlanStorey storey, RoomFinder rooms)
    {
        Areas.Clear();
        Outlines.Clear();
        FloorCuts.Clear();
        RailedCuts.Clear();
        Holes.Clear();
        CeilingCuts.Clear();
        Gaps.Clear();
        _spare.AddRange(Stairs);
        Stairs.Clear();
        rooms.FindAreas(storey, Areas);
        for (int i = 0; i < Areas.Count; i++)
        {
            Vector2[] grown = SlabMaker.Grow(plan, Areas[i]);
            Outlines.Add(grown);
        }
    }

    /// <summary>Notes one hole that stays open, in one piece or more.</summary>
    public void AddHole(ReadOnlySpan<Vector2[]> pieces)
    {
        Vector2 min = new Vector2(float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity);
        for (int i = 0; i < pieces.Length; i++)
        {
            Vector2 low;
            Vector2 high;
            PlanGeometry.GetBounds(pieces[i], out low, out high);
            min = Vector2.Min(min, low);
            max = Vector2.Max(max, high);
        }

        Holes.Add(min);
        Holes.Add(max);
    }

    /// <summary>A layout to lay one of its stairs in, kept only once it is added to <see cref="Stairs"/>.</summary>
    public StairsLayout TakeLayout()
    {
        int last = _spare.Count - 1;
        if (last < 0)
        {
            return new StairsLayout();
        }

        StairsLayout layout = _spare[last];
        _spare.RemoveAt(last);
        return layout;
    }

    /// <summary>Whether the storey has a floor at the point, cut or not.</summary>
    public bool HasFloor(Vector2 point)
    {
        for (int i = 0; i < Outlines.Count; i++)
        {
            if (PlanGeometry.Contains(Outlines[i], point))
            {
                return true;
            }
        }

        return false;
    }
}

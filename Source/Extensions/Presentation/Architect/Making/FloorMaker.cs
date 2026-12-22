using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// Makes a storey's floors and flat ceilings, one slab of the building's floor thickness for each area its walls close
/// (<see cref="RoomFinder.FindAreas"/>), under the storey's level or over its walls. A slab reaches the centre line of a wall shared with
/// another area and the outer face of a wall with the outside beyond it, so slabs meet without overlapping and no wall stands over air;
/// an area its walls no longer close has none.
/// </summary>
public sealed class FloorMaker
{
    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly RoomFinder _finder = new RoomFinder();
    private readonly List<RoomArea> _areas = new List<RoomArea>();
    private Vector2[] _grown = new Vector2[16];
    private float[] _distances = new float[16];
    private Vector3[] _loop = new Vector3[16];

    /// <summary>The areas the storey's walls close, as the last <see cref="Make"/> found them.</summary>
    public IReadOnlyList<RoomArea> Areas
    {
        get { return _areas; }
    }

    /// <summary>Adds a slab for each closed area, the floors under the level or the ceilings over the walls; none when no area is closed.</summary>
    public void Make(BuildingPlan plan, PlanStorey storey, bool ceiling, List<Solid> into)
    {
        into.Clear();
        _areas.Clear();
        _finder.FindAreas(storey, _areas);
        float bottom = storey.Level - plan.Floor;
        if (ceiling)
        {
            bottom = storey.Level + storey.Height;
        }

        for (int a = 0; a < _areas.Count; a++)
        {
            Solid? slab = MakeSlab(plan, _areas[a], bottom);
            if (slab is not null)
            {
                into.Add(slab);
            }
        }
    }

    private Solid? MakeSlab(BuildingPlan plan, RoomArea area, float bottom)
    {
        int count = area.Points.Length;
        if (_grown.Length < count)
        {
            _grown = new Vector2[count * 2];
            _distances = new float[count * 2];
            _loop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _distances[i] = 0;
            if (area.Outer[i])
            {
                _distances[i] = plan.GetThickness(area.Walls[i]) / 2;
            }
        }

        ReadOnlySpan<Vector2> points = area.Points;
        ReadOnlySpan<float> distances = new ReadOnlySpan<float>(_distances, 0, count);
        Span<Vector2> grown = new Span<Vector2>(_grown, 0, count);
        PlanGeometry.Offset(points, distances, grown);
        for (int i = 0; i < count; i++)
        {
            _loop[i] = new Vector3(grown[i].X, bottom, grown[i].Y);
        }

        _shells.Clear();
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, count);
        Vector3 up = new Vector3(0, plan.Floor, 0);
        _shells.AddPrism(loop, up);
        return _shells.Build();
    }
}

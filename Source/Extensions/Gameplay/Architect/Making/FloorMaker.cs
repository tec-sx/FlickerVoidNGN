using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Gameplay.Architect.Making;

/// <summary>
/// Makes a storey's floor and its flat ceiling: the outside walls' loop, an arc's points on it, grown out to their outer sides, laid as a slab of the
/// building's floor thickness under the storey's level, or over its walls.
/// </summary>
public sealed class FloorMaker
{
    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly List<PlanCorner> _corners = new List<PlanCorner>();
    private readonly List<PlanWall> _walls = new List<PlanWall>();
    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<float> _halves = new List<float>();
    private Vector2[] _outline = new Vector2[16];
    private Vector2[] _grown = new Vector2[16];
    private float[] _distances = new float[16];
    private Vector3[] _loop = new Vector3[16];

    /// <summary>The outer outline of the outside walls, an arc's points on it; false when they close no single loop.</summary>
    public bool TryGetOutline(BuildingPlan plan, PlanStorey storey, out ReadOnlySpan<Vector2> outline)
    {
        outline = ReadOnlySpan<Vector2>.Empty;
        if (!PlanGeometry.TryGetOutline(storey, _corners, _walls))
        {
            return false;
        }

        _points.Clear();
        _halves.Clear();
        int corners = _corners.Count;
        for (int i = 0; i < corners; i++)
        {
            PlanWall wall = _walls[i];
            float half = plan.GetThickness(wall) / 2;
            if (!wall.IsArc)
            {
                Vector2 point = PlanGeometry.PointOf(_corners[i]);
                _points.Add(point);
                _halves.Add(half);
                continue;
            }

            // The loop walks the arc from this corner to the next, so it runs the path backwards when the wall ends here.
            PlanGeometry.TryGetPath(storey, wall, _path);
            bool backwards = wall.To == _corners[i].Id;
            int pieces = _path.Count - 1;
            for (int p = 0; p < pieces; p++)
            {
                int at = p;
                if (backwards)
                {
                    at = pieces - p;
                }

                _points.Add(_path[at]);
                _halves.Add(half);
            }
        }

        int count = _points.Count;
        if (_outline.Length < count)
        {
            _outline = new Vector2[count * 2];
            _grown = new Vector2[count * 2];
            _distances = new float[count * 2];
            _loop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _outline[i] = _points[i];
            _distances[i] = _halves[i];
        }

        ReadOnlySpan<Vector2> points = new ReadOnlySpan<Vector2>(_outline, 0, count);
        ReadOnlySpan<float> distances = new ReadOnlySpan<float>(_distances, 0, count);
        Span<Vector2> grown = new Span<Vector2>(_grown, 0, count);
        PlanGeometry.Offset(points, distances, grown);
        outline = grown;
        return true;
    }

    /// <summary>The floor's slab under the level, or the ceiling's over the walls; null when the outside walls close no loop.</summary>
    public Solid? Make(BuildingPlan plan, PlanStorey storey, bool ceiling)
    {
        ReadOnlySpan<Vector2> outline;
        if (!TryGetOutline(plan, storey, out outline))
        {
            return null;
        }

        float bottom = storey.Level - plan.Floor;
        if (ceiling)
        {
            bottom = storey.Level + storey.Height;
        }

        for (int i = 0; i < outline.Length; i++)
        {
            _loop[i] = new Vector3(outline[i].X, bottom, outline[i].Y);
        }

        _shells.Clear();
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, outline.Length);
        Vector3 up = new Vector3(0, plan.Floor, 0);
        _shells.AddPrism(loop, up);
        return _shells.Build();
    }
}

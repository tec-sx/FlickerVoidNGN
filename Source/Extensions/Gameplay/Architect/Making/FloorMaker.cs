using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Gameplay.Architect.Making;

/// <summary>
/// Makes a storey's floor and its flat ceiling: the outside walls' loop grown out to their outer sides, laid as a slab of the
/// building's floor thickness under the storey's level, or over its walls.
/// </summary>
public sealed class FloorMaker
{
    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly List<PlanCorner> _corners = new List<PlanCorner>();
    private readonly List<PlanWall> _walls = new List<PlanWall>();
    private Vector2[] _outline = new Vector2[16];
    private Vector2[] _grown = new Vector2[16];
    private float[] _distances = new float[16];
    private Vector3[] _loop = new Vector3[16];

    /// <summary>The outer outline of the outside walls; false when they close no single loop.</summary>
    public bool TryGetOutline(BuildingPlan plan, PlanStorey storey, out ReadOnlySpan<Vector2> outline)
    {
        outline = ReadOnlySpan<Vector2>.Empty;
        if (!PlanGeometry.TryGetOutline(storey, _corners, _walls))
        {
            return false;
        }

        int count = _corners.Count;
        if (_outline.Length < count)
        {
            _outline = new Vector2[count * 2];
            _grown = new Vector2[count * 2];
            _distances = new float[count * 2];
            _loop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _outline[i] = PlanGeometry.PointOf(_corners[i]);
            _distances[i] = plan.GetThickness(_walls[i]) / 2;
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

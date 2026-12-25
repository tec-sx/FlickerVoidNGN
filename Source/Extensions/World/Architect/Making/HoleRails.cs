using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Finds where a storey's floor needs a railing: along the rims of its holes that are to have one, taken together, but not where one
/// steps over the rim from a stair or a lift, where a wall stands along it, or where no floor is beyond it.
/// </summary>
public sealed class HoleRails
{
    private const float Out = 0.04f;
    private const float Shortest = 0.3f;

    private readonly PlanOverlay _overlay = new PlanOverlay();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<int> _sizes = new List<int>();
    private readonly List<Vector2> _path = new List<Vector2>();

    /// <summary>Adds the lines to put rails along, at the storey's floor.</summary>
    public void Find(BuildingPlan plan, PlanStorey storey, StoreyWork work, List<RailLine> into)
    {
        if (work.RailedCuts.Count == 0)
        {
            return;
        }

        _overlay.Clear();
        for (int i = 0; i < work.FloorCuts.Count; i++)
        {
            _overlay.AddLoop(work.FloorCuts[i], 0);
        }

        _overlay.Build();
        _overlay.GetOutlines(1, 0, _points, _sizes);
        int start = 0;
        for (int i = 0; i < _sizes.Count; i++)
        {
            for (int p = 0; p < _sizes[i]; p++)
            {
                Vector2 from = _points[start + p];
                Vector2 to = _points[start + ((p + 1) % _sizes[i])];
                AddEdge(plan, storey, work, from, to, into);
            }

            start += _sizes[i];
        }
    }

    // The hole is on the left of the edge, the floor on its right.
    private void AddEdge(BuildingPlan plan, PlanStorey storey, StoreyWork work, Vector2 from, Vector2 to, List<RailLine> into)
    {
        float length = Vector2.Distance(from, to);
        if (length < Shortest / 2)
        {
            return;
        }

        Vector2 way = (to - from) / length;
        Vector2 left = PlanGeometry.Left(way);
        Vector2 middle = (from + to) / 2;
        if (!IsRailed(work, middle + (left * 0.01f)) || !work.HasFloor(middle - (left * 0.05f)) || RunsAlongWall(plan, storey, from, to))
        {
            return;
        }

        float open = length;
        float shut = length;
        for (int i = 0; i + 1 < work.Gaps.Count; i += 2)
        {
            Vector2 one = work.Gaps[i] - from;
            Vector2 other = work.Gaps[i + 1] - from;
            if (MathF.Abs(Vector2.Dot(one, left)) > 0.03f || MathF.Abs(Vector2.Dot(other, left)) > 0.03f)
            {
                continue;
            }

            float first = Vector2.Dot(one, way);
            float second = Vector2.Dot(other, way);
            open = Math.Clamp(MathF.Min(first, second), 0, length);
            shut = Math.Clamp(MathF.Max(first, second), 0, length);
            break;
        }

        AddLine(from, way, left, 0, open, into);
        AddLine(from, way, left, shut, length, into);
    }

    private static void AddLine(Vector2 from, Vector2 way, Vector2 left, float start, float end, List<RailLine> into)
    {
        if (end - start < Shortest)
        {
            return;
        }

        Vector2 a = from + (way * (start - Out)) - (left * Out);
        Vector2 b = from + (way * (end + Out)) - (left * Out);
        into.Add(new RailLine(new Vector3(a.X, 0, a.Y), new Vector3(b.X, 0, b.Y), StairsLayout.GuardHeight, 0));
    }

    private static bool IsRailed(StoreyWork work, Vector2 point)
    {
        for (int i = 0; i < work.RailedCuts.Count; i++)
        {
            if (PlanGeometry.Contains(work.RailedCuts[i], point))
            {
                return true;
            }
        }

        return false;
    }

    private bool RunsAlongWall(BuildingPlan plan, PlanStorey storey, Vector2 from, Vector2 to)
    {
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if (!PlanGeometry.TryGetPath(storey, wall, _path))
            {
                continue;
            }

            float reach = (plan.GetThickness(wall) / 2) + 0.15f;
            Vector2 near = Vector2.Lerp(from, to, 0.1f);
            Vector2 far = Vector2.Lerp(from, to, 0.9f);
            float nearOff;
            float farOff;
            PlanGeometry.Project(_path, near, out nearOff);
            PlanGeometry.Project(_path, far, out farOff);
            if (nearOff <= reach && farOff <= reach)
            {
                return true;
            }
        }

        return false;
    }
}

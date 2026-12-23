using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Makes a storey's floors and flat ceilings, one slab of the building's floor thickness for each area its walls close
/// (<see cref="RoomFinder.FindAreas"/>), under the storey's level or over its walls, without what is cut out of it: stairs' and
/// shafts' holes, free ones, and for a ceiling the floor of the storey above. A slab reaches the centre line of a wall shared with
/// another area and the outer face of a wall with the outside beyond it, so slabs meet without overlapping and no wall stands over air;
/// an area its walls no longer close has none.
/// </summary>
public sealed class SlabMaker
{
    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly PlanOverlay _overlay = new PlanOverlay();
    private Vector3[] _loop = new Vector3[16];

    /// <summary>The outline a slab over the area has: its centre lines, moved out to the outer face where the outside is beyond.</summary>
    public static Vector2[] Grow(BuildingPlan plan, RoomArea area)
    {
        int count = area.Points.Length;
        float[] distances = new float[count];
        for (int i = 0; i < count; i++)
        {
            if (area.Outer[i])
            {
                distances[i] = plan.GetThickness(area.Walls[i]) / 2;
            }
        }

        Vector2[] grown = new Vector2[count];
        PlanGeometry.Offset(area.Points, distances, grown);
        return grown;
    }

    /// <summary>
    /// A slab for each outline between the heights, without the parts inside any of the cuts; one with nothing left makes null, so
    /// the slabs keep the outlines' places.
    /// </summary>
    public void Make(List<Vector2[]> outlines, float bottom, float thickness, List<Vector2[]> cuts, List<Solid?> into)
    {
        into.Clear();
        for (int i = 0; i < outlines.Count; i++)
        {
            Solid? slab = MakeSlab(outlines[i], bottom, thickness, cuts);
            into.Add(slab);
        }
    }

    private Solid? MakeSlab(Vector2[] outline, float bottom, float thickness, List<Vector2[]> cuts)
    {
        _shells.Clear();
        Vector3 up = new Vector3(0, thickness, 0);
        _overlay.Clear();
        bool cut = false;
        for (int i = 0; i < cuts.Count; i++)
        {
            if (Meet(outline, cuts[i]))
            {
                _overlay.AddLoop(cuts[i], 1);
                cut = true;
            }
        }

        if (!cut)
        {
            AddLoop(outline, bottom, up);
            return _shells.Build();
        }

        _overlay.AddLoop(outline, 0);
        _overlay.Build();
        for (int face = 0; face < _overlay.FaceCount; face++)
        {
            if (_overlay.GetLayers(face) == 1)
            {
                ReadOnlySpan<Vector2> points = _overlay.GetFace(face);
                AddLoop(points, bottom, up);
            }
        }

        return _shells.Build();
    }

    private void AddLoop(ReadOnlySpan<Vector2> points, float bottom, Vector3 up)
    {
        int count = points.Length;
        if (_loop.Length < count)
        {
            _loop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _loop[i] = new Vector3(points[i].X, bottom, points[i].Y);
        }

        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, count);
        _shells.AddPrism(loop, up);
    }

    // Whether the bounds of two outlines overlap.
    private static bool Meet(Vector2[] first, Vector2[] second)
    {
        Vector2 firstMin;
        Vector2 firstMax;
        Vector2 secondMin;
        Vector2 secondMax;
        PlanGeometry.GetBounds(first, out firstMin, out firstMax);
        PlanGeometry.GetBounds(second, out secondMin, out secondMax);
        return firstMin.X < secondMax.X && secondMin.X < firstMax.X && firstMin.Y < secondMax.Y && secondMin.Y < firstMax.Y;
    }
}

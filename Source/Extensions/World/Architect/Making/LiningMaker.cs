using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// The skin on one side of a part, so that it shows another material there: the paper on the room side of a wall, open where the wall
/// is, and the plaster over a floor's edge in the outside wall. It is the part's own faces, a few millimetres off it, and only seen.
/// </summary>
public sealed class LiningMaker
{
    private const float Off = 0.004f;

    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<int> _corners = new List<int>();
    private readonly List<int> _sizes = new List<int>();

    /// <summary>The lining of a wall made for the storey, or null for one no face of which looks into it.</summary>
    public Solid? MakePaper(PlanStorey storey, PlanWall wall, Solid made, StoreyWork work)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return null;
        }

        return Make(made, work, true);
    }

    /// <summary>The skin over the edges of a floor that the outside looks at, or null for one with none.</summary>
    public Solid? MakeEdge(Solid floor, StoreyWork work)
    {
        _path.Clear();
        return Make(floor, work, false);
    }

    // The upright faces that look into the storey, or out of it; those across a wall, its ends and the sides of its openings, are left.
    private Solid? Make(Solid made, StoreyWork work, bool inwards)
    {
        _points.Clear();
        _corners.Clear();
        _sizes.Clear();
        for (int face = 0; face < made.FaceCount; face++)
        {
            Vector3 normal = made.GetNormal(face);
            if (MathF.Abs(normal.Y) > 0.01f)
            {
                continue;
            }

            ReadOnlySpan<int> corners = made.GetFace(face);
            Vector3 middle = Vector3.Zero;
            for (int i = 0; i < corners.Length; i++)
            {
                middle += made.GetPoint(corners[i]);
            }

            middle /= corners.Length;
            Vector2 at = new Vector2(middle.X, middle.Z);
            Vector2 across = new Vector2(normal.X, normal.Z);
            if (work.HasFloor(at + (across * 0.05f)) != inwards || IsEnd(at, across))
            {
                continue;
            }

            for (int i = 0; i < corners.Length; i++)
            {
                _corners.Add(_points.Count);
                _points.Add(made.GetPoint(corners[i]) + (normal * Off));
            }

            _sizes.Add(corners.Length);
        }

        if (_sizes.Count == 0)
        {
            return null;
        }

        Solid? lining;
        string problem;
        Vector3[] points = _points.ToArray();
        int[] order = _corners.ToArray();
        int[] sizes = _sizes.ToArray();
        Solid.TryCreateOpen(points, order, sizes, out lining, out problem);
        return lining;
    }

    private bool IsEnd(Vector2 at, Vector2 across)
    {
        if (_path.Count == 0)
        {
            return false;
        }

        float distance;
        float along = PlanGeometry.Project(_path, at, out distance);
        Vector2 way;
        PlanGeometry.GetAlong(_path, along, out way);
        return MathF.Abs(Vector2.Dot(across, way)) > 0.5f;
    }
}

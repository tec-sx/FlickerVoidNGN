using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// What a part shows besides its own material: the paper on the room side of a wall, open where the wall is, the boards on a floor and
/// the paint under it, each the part's own faces a few millimetres off it and with no edge to be seen, and the skirting along the foot
/// of a wall. All of it is only seen.
/// </summary>
public sealed class LiningMaker
{
    /// <summary>How high a skirting stands, and how far it stands out of its wall.</summary>
    public const float SkirtingHeight = 0.1f;

    public const float SkirtingDepth = 0.015f;

    private const float Off = 0.004f;
    private const float Tiny = 0.001f;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<Vector3> _points = new List<Vector3>();
    private readonly List<int> _corners = new List<int>();
    private readonly List<int> _sizes = new List<int>();
    private readonly Vector3[] _foot = new Vector3[4];

    /// <summary>The paper of a wall made for the storey, or null for one no face of which looks into it.</summary>
    public Solid? MakePaper(PlanStorey storey, PlanWall wall, Solid made, StoreyWork work)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return null;
        }

        Clear();
        for (int face = 0; face < made.FaceCount; face++)
        {
            if (LooksIn(made, face, work))
            {
                AddFace(made, face);
            }
        }

        return Build();
    }

    /// <summary>The boards on a slab, or the paint under it.</summary>
    public Solid? MakeFinish(Solid slab, bool over)
    {
        float way = -1;
        if (over)
        {
            way = 1;
        }

        Clear();
        for (int face = 0; face < slab.FaceCount; face++)
        {
            Vector3 normal = slab.GetNormal(face);
            if (normal.Y * way > 0.99f)
            {
                AddFace(slab, face);
            }
        }

        return Build();
    }

    /// <summary>The skirting on each side of the wall that looks into the storey, open where the wall is open to the floor; null with none.</summary>
    public Solid? MakeSkirting(PlanStorey storey, PlanWall wall, Solid made, StoreyWork work)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return null;
        }

        _shells.Clear();
        for (int face = 0; face < made.FaceCount; face++)
        {
            if (!LooksIn(made, face, work))
            {
                continue;
            }

            ReadOnlySpan<int> corners = made.GetFace(face);
            Vector3 stand = made.GetNormal(face) * SkirtingDepth;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 from = made.GetPoint(corners[i]);
                Vector3 to = made.GetPoint(corners[(i + 1) % corners.Length]);
                if (MathF.Abs(from.Y - storey.Level) > Tiny || MathF.Abs(to.Y - storey.Level) > Tiny)
                {
                    continue;
                }

                _foot[0] = from;
                _foot[1] = to;
                _foot[2] = to + stand;
                _foot[3] = from + stand;
                _shells.AddPrism(_foot, new Vector3(0, SkirtingHeight, 0));
            }
        }

        return _shells.Build();
    }

    // Whether the face is upright and looks into the storey; those across a wall, its ends and the sides of its openings, do not.
    private bool LooksIn(Solid made, int face, StoreyWork work)
    {
        Vector3 normal = made.GetNormal(face);
        if (MathF.Abs(normal.Y) > 0.01f)
        {
            return false;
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
        return work.HasFloor(at + (across * 0.05f)) && !IsEnd(at, across);
    }

    private void Clear()
    {
        _points.Clear();
        _corners.Clear();
        _sizes.Clear();
    }

    private void AddFace(Solid made, int face)
    {
        ReadOnlySpan<int> corners = made.GetFace(face);
        Vector3 off = made.GetNormal(face) * Off;
        for (int i = 0; i < corners.Length; i++)
        {
            _corners.Add(_points.Count);
            _points.Add(made.GetPoint(corners[i]) + off);
        }

        _sizes.Add(corners.Length);
    }

    private Solid? Build()
    {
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
        float distance;
        float along = PlanGeometry.Project(_path, at, out distance);
        Vector2 way;
        PlanGeometry.GetAlong(_path, along, out way);
        return MathF.Abs(Vector2.Dot(across, way)) > 0.5f;
    }
}

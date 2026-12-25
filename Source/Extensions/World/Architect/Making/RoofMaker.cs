using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Makes a roof over a storey's outline less what the storey above covers: flat with a rim, one slope, a hip roof on the outline's
/// straight skeleton, or one with ends upright in gables; and the wall pieces that close what is open under it.
/// </summary>
public sealed class RoofMaker
{
    private const float RimWidth = 0.15f;

    // The roof lies this much over the walls' tops, so their faces never share a plane.
    private const float Clear = 0.01f;

    private readonly PlanOverlay _overlay = new PlanOverlay();
    private readonly StraightSkeleton _skeleton = new StraightSkeleton();
    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly ShellBuilder _fills = new ShellBuilder();
    private readonly List<Vector2> _outlinePoints = new List<Vector2>();
    private readonly List<int> _outlineSizes = new List<int>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<int> _sizes = new List<int>();
    private readonly List<Vector2> _grown = new List<Vector2>();
    private readonly List<int> _next = new List<int>();
    private readonly List<int> _previous = new List<int>();
    private readonly List<bool> _abuts = new List<bool>();
    private readonly List<int> _walls = new List<int>();
    private readonly List<bool> _gabled = new List<bool>();
    private readonly List<Vector2> _tops = new List<Vector2>();
    private readonly List<Vector3> _loop = new List<Vector3>();
    private readonly List<Vector2> _path = new List<Vector2>();
    private float _base;
    private float _slope;
    private float _drop;

    /// <summary>The roof itself; null when nothing could be made.</summary>
    public Solid? Roof { get; private set; }

    /// <summary>What closes the walls up to it; null when nothing is open.</summary>
    public Solid? Fills { get; private set; }

    /// <summary>Its sides' edges at the top, two points each, for the editor to draw.</summary>
    public List<Vector3> Lines { get; } = new List<Vector3>();

    /// <summary>Its rim over the walls, for the editor to pick: two points each edge, whose wall is at half the place in <see cref="EaveWalls"/>.</summary>
    public List<Vector3> Eaves { get; } = new List<Vector3>();

    /// <summary>The wall under each edge of <see cref="Eaves"/>; 0 for one with none.</summary>
    public List<int> EaveWalls { get; } = new List<int>();

    /// <summary>The walls that end in a gable as it was made, told or chosen.</summary>
    public List<int> GabledWalls { get; } = new List<int>();

    /// <summary>How high its highest point lies over the walls' tops.</summary>
    public float Ridge { get; private set; }

    /// <summary>Makes the roof over the outlines less those above, with what is wrong told after the words.</summary>
    public void Make(BuildingPlan plan, PlanStorey storey, PlanRoof roof, List<Vector2[]> outlines, List<Vector2[]> above, string what, List<string> problems)
    {
        Roof = null;
        Fills = null;
        Ridge = 0;
        Lines.Clear();
        Eaves.Clear();
        EaveWalls.Clear();
        GabledWalls.Clear();
        _shells.Clear();
        _fills.Clear();
        _base = storey.Level + storey.Height + Clear;
        if (storey.Ceiling)
        {
            _base += plan.Floor;
        }

        float pitch = roof.Pitch * MathF.PI / 180;
        _slope = MathF.Tan(pitch);
        _drop = roof.Thickness / MathF.Cos(pitch);
        _overlay.Clear();
        for (int i = 0; i < outlines.Count; i++)
        {
            _overlay.AddLoop(outlines[i], 0);
        }

        for (int i = 0; i < above.Count; i++)
        {
            _overlay.AddLoop(above[i], 1);
        }

        _overlay.Build();
        _overlay.GetOutlines(1, 2, _outlinePoints, _outlineSizes);
        ReadOnlySpan<Vector2> all = CollectionsMarshal.AsSpan(_outlinePoints);
        int first = 0;
        bool any = false;
        for (int i = 0; i < _outlineSizes.Count; i++)
        {
            ReadOnlySpan<Vector2> rim = all.Slice(first, _outlineSizes[i]);
            first += _outlineSizes[i];
            if (PlanGeometry.SignedArea(rim) < 0.05f)
            {
                continue;
            }

            any = true;
            TakeRim(plan, storey, roof, rim, above);
            MakeRim(plan, roof, what, problems);
            AddEaves();
        }

        if (!any)
        {
            problems.Add(what + " covers nothing: the storey above stands on all of it.");
            return;
        }

        Roof = _shells.Build();
        Fills = _fills.Build();
        if (Roof is null)
        {
            problems.Add(what + " cannot be made: " + _shells.Problem + ".");
        }
    }

    private void AddEaves()
    {
        for (int e = 0; e < _grown.Count; e++)
        {
            Vector2 start = _grown[e];
            Vector2 end = _grown[_next[e]];
            Eaves.Add(new Vector3(start.X, _base, start.Y));
            Eaves.Add(new Vector3(end.X, _base, end.Y));
            EaveWalls.Add(_walls[e]);
        }
    }

    // One outer outline with the holes in it, cleaned, each edge's wall and whether it lies against the storey above, and all grown.
    private void TakeRim(BuildingPlan plan, PlanStorey storey, PlanRoof roof, ReadOnlySpan<Vector2> rim, List<Vector2[]> above)
    {
        _points.Clear();
        _sizes.Clear();
        AddClean(rim);
        ReadOnlySpan<Vector2> all = CollectionsMarshal.AsSpan(_outlinePoints);
        int first = 0;
        for (int i = 0; i < _outlineSizes.Count; i++)
        {
            ReadOnlySpan<Vector2> hole = all.Slice(first, _outlineSizes[i]);
            first += _outlineSizes[i];
            if (PlanGeometry.SignedArea(hole) < -0.05f && PlanGeometry.Contains(rim, hole[0]))
            {
                AddClean(hole);
            }
        }

        _next.Clear();
        _previous.Clear();
        _abuts.Clear();
        _walls.Clear();
        _grown.Clear();
        first = 0;
        for (int i = 0; i < _sizes.Count; i++)
        {
            int count = _sizes[i];
            for (int e = 0; e < count; e++)
            {
                _next.Add(first + ((e + 1) % count));
                _previous.Add(first + ((e + count - 1) % count));
            }

            first += count;
        }

        for (int e = 0; e < _points.Count; e++)
        {
            Vector2 start = _points[e];
            Vector2 end = _points[_next[e]];
            Vector2 way = Vector2.Normalize(end - start);
            Vector2 beside = ((start + end) / 2) - (PlanGeometry.Left(way) * 0.05f);
            bool abuts = false;
            for (int i = 0; i < above.Count && !abuts; i++)
            {
                abuts = PlanGeometry.Contains(above[i], beside);
            }

            _abuts.Add(abuts);
            _walls.Add(FindWall(plan, storey, start, end));
        }

        for (int e = 0; e < _points.Count; e++)
        {
            int before = _previous[e];
            Vector2 at = _points[e];
            Vector2 wayBefore = Vector2.Normalize(at - _points[before]);
            Vector2 wayAfter = Vector2.Normalize(_points[_next[e]] - at);
            Vector2 movedBefore = at - (PlanGeometry.Left(wayBefore) * GetOverhang(roof, before));
            Vector2 movedAfter = at - (PlanGeometry.Left(wayAfter) * GetOverhang(roof, e));
            Vector2 met;
            if (!PlanGeometry.Meet(movedBefore, wayBefore, movedAfter, wayAfter, out met))
            {
                met = movedAfter;
            }

            _grown.Add(met);
        }
    }

    private float GetOverhang(PlanRoof roof, int edge)
    {
        if (_abuts[edge])
        {
            return 0;
        }

        return roof.Overhang;
    }

    // The loop without points nearer than a millimetre or on a straight line.
    private void AddClean(ReadOnlySpan<Vector2> loop)
    {
        int first = _points.Count;
        for (int i = 0; i < loop.Length; i++)
        {
            Vector2 before = loop[(i + loop.Length - 1) % loop.Length];
            Vector2 after = loop[(i + 1) % loop.Length];
            Vector2 arrives = loop[i] - before;
            Vector2 leaves = after - loop[i];
            if (arrives.LengthSquared() < 1e-6f || leaves.LengthSquared() < 1e-6f)
            {
                continue;
            }

            float turn = PlanGeometry.Cross(Vector2.Normalize(arrives), Vector2.Normalize(leaves));
            if (MathF.Abs(turn) > 0.001f)
            {
                _points.Add(loop[i]);
            }
        }

        _sizes.Add(_points.Count - first);
    }

    // The outside wall whose face the edge is; 0 for none.
    private int FindWall(BuildingPlan plan, PlanStorey storey, Vector2 start, Vector2 end)
    {
        Vector2 middle = (start + end) / 2;
        int found = 0;
        float least = float.MaxValue;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            if (!PlanGeometry.TryGetPath(storey, wall, _path))
            {
                continue;
            }

            float distance;
            PlanGeometry.Project(_path, middle, out distance);
            if (distance < plan.GetThickness(wall) + 0.05f && distance < least)
            {
                least = distance;
                found = wall.Id;
            }
        }

        return found;
    }

    private void MakeRim(BuildingPlan plan, PlanRoof roof, string what, List<string> problems)
    {
        if (roof.Kind == RoofKindType.Flat)
        {
            MakeFlat(roof);
            return;
        }

        if (roof.Kind == RoofKindType.Shed)
        {
            MakeShed(plan, roof);
            return;
        }

        ReadOnlySpan<Vector2> grown = CollectionsMarshal.AsSpan(_grown);
        ReadOnlySpan<int> sizes = CollectionsMarshal.AsSpan(_sizes);
        if (!_skeleton.Build(grown, sizes))
        {
            problems.Add(what + " could not be folded over this outline; it is made flat.");
            MakeFlat(roof);
            return;
        }

        MakeFolded(plan, roof, what, problems);
    }

    private void MakeFlat(PlanRoof roof)
    {
        CoverGrown(0, Vector2.Zero, 0, roof.Thickness, roof.Thickness);
        Ridge = MathF.Max(Ridge, roof.Thickness + roof.Parapet);
        if (roof.Parapet <= 0)
        {
            return;
        }

        float bottom = _base + roof.Thickness;
        Vector3 up = new Vector3(0, roof.Parapet, 0);
        for (int e = 0; e < _grown.Count; e++)
        {
            if (_abuts[e])
            {
                continue;
            }

            Vector2 start = _grown[e];
            Vector2 end = _grown[_next[e]];
            Vector2 innerStart = GetInner(e);
            Vector2 innerEnd = GetInner(_next[e]);
            _loop.Clear();
            _loop.Add(new Vector3(start.X, bottom, start.Y));
            _loop.Add(new Vector3(end.X, bottom, end.Y));
            _loop.Add(new Vector3(innerEnd.X, bottom, innerEnd.Y));
            _loop.Add(new Vector3(innerStart.X, bottom, innerStart.Y));
            _shells.AddPrism(CollectionsMarshal.AsSpan(_loop), up);
        }
    }

    // A grown corner drawn in by the rim's width.
    private Vector2 GetInner(int corner)
    {
        Vector2 at = _grown[corner];
        Vector2 wayBefore = Vector2.Normalize(at - _grown[_previous[corner]]);
        Vector2 wayAfter = Vector2.Normalize(_grown[_next[corner]] - at);
        Vector2 movedBefore = at + (PlanGeometry.Left(wayBefore) * RimWidth);
        Vector2 movedAfter = at + (PlanGeometry.Left(wayAfter) * RimWidth);
        Vector2 met;
        if (!PlanGeometry.Meet(movedBefore, wayBefore, movedAfter, wayAfter, out met))
        {
            met = movedAfter;
        }

        return met;
    }

    // The grown outline less its holes on a plane: how high it is at the distance along the normal, and how thick straight down.
    private void CoverGrown(float slope, Vector2 normal, float offset, float raise, float thickness)
    {
        _overlay.Clear();
        ReadOnlySpan<Vector2> grown = CollectionsMarshal.AsSpan(_grown);
        int first = 0;
        for (int i = 0; i < _sizes.Count; i++)
        {
            ReadOnlySpan<Vector2> loop = grown.Slice(first, _sizes[i]);
            first += _sizes[i];
            _overlay.AddLoop(loop, Math.Min(i, 1));
        }

        _overlay.Build();
        Vector3 down = new Vector3(0, -thickness, 0);
        for (int f = 0; f < _overlay.FaceCount; f++)
        {
            if (_overlay.GetLayers(f) != 1)
            {
                continue;
            }

            ReadOnlySpan<Vector2> face = _overlay.GetFace(f);
            _loop.Clear();
            for (int i = 0; i < face.Length; i++)
            {
                float height = _base + raise + ((Vector2.Dot(face[i], normal) - offset) * slope);
                Ridge = MathF.Max(Ridge, height - _base);
                _loop.Add(new Vector3(face[i].X, height, face[i].Y));
            }

            AddSide(down);
        }
    }

    private void AddSide(Vector3 down)
    {
        _shells.AddPrism(CollectionsMarshal.AsSpan(_loop), down);
        for (int i = 0; i < _loop.Count; i++)
        {
            Lines.Add(_loop[i]);
            Lines.Add(_loop[(i + 1) % _loop.Count]);
        }
    }

    private void MakeShed(BuildingPlan plan, PlanRoof roof)
    {
        int eave = -1;
        float longest = 0;
        for (int e = 0; e < _points.Count; e++)
        {
            float length = Vector2.Distance(_points[e], _points[_next[e]]);
            bool chosen = roof.Eave > 0 && _walls[e] == roof.Eave;
            if (chosen || (!_abuts[e] && length > longest + 0.01f))
            {
                longest = length;
                eave = e;
            }

            if (chosen)
            {
                break;
            }
        }

        if (eave < 0)
        {
            eave = 0;
        }

        Vector2 way = Vector2.Normalize(_points[_next[eave]] - _points[eave]);
        Vector2 normal = PlanGeometry.Left(way);

        // Over the eave wall's outer face the roof's top is at the wall's top.
        float offset = Vector2.Dot(normal, _points[eave]);
        CoverGrown(_slope, normal, offset, 0, _drop);
        for (int e = 0; e < _points.Count; e++)
        {
            if (e == eave || _abuts[e])
            {
                continue;
            }

            Vector2 start = _points[e];
            Vector2 end = _points[_next[e]];
            float startTop = ((Vector2.Dot(normal, start) - offset) * _slope) - _drop;
            float endTop = ((Vector2.Dot(normal, end) - offset) * _slope) - _drop;
            _tops.Clear();
            if (startTop > 0 && endTop > 0)
            {
                _tops.Add(new Vector2(0, startTop));
                _tops.Add(new Vector2(1, endTop));
            }
            else if (startTop > 0 || endTop > 0)
            {
                float zero = startTop / (startTop - endTop);
                if (startTop > 0)
                {
                    _tops.Add(new Vector2(0, startTop));
                    _tops.Add(new Vector2(zero, 0));
                }
                else
                {
                    _tops.Add(new Vector2(zero, 0));
                    _tops.Add(new Vector2(1, endTop));
                }
            }

            Fill(plan, e);
        }
    }

    // A wall piece over the edge under the tops: shares of its length with heights over the walls' tops, from its start to its end.
    private void Fill(BuildingPlan plan, int edge)
    {
        if (_tops.Count < 2)
        {
            return;
        }

        Vector2 start = _points[edge];
        Vector2 along = _points[_next[edge]] - start;
        float bottom = _base - Clear;
        _loop.Clear();
        Vector2 low = start + (along * _tops[0].X);
        Vector2 high = start + (along * _tops[_tops.Count - 1].X);
        _loop.Add(new Vector3(low.X, bottom, low.Y));
        _loop.Add(new Vector3(high.X, bottom, high.Y));
        for (int i = _tops.Count - 1; i >= 0; i--)
        {
            if (_tops[i].Y < 0.001f)
            {
                continue;
            }

            Vector2 at = start + (along * _tops[i].X);
            _loop.Add(new Vector3(at.X, _base + _tops[i].Y, at.Y));
        }

        Vector2 inwards = PlanGeometry.Left(Vector2.Normalize(along)) * plan.Wall;
        Vector3 across = new Vector3(inwards.X, 0, inwards.Y);
        _fills.AddPrism(CollectionsMarshal.AsSpan(_loop), across);
    }

    // Each side of the skeleton lifted to the pitch, the sides that end upright left out and their neighbours drawn over them.
    private void MakeFolded(BuildingPlan plan, PlanRoof roof, string what, List<string> problems)
    {
        ChooseGables(roof, what, problems);
        Vector3 down = new Vector3(0, -_drop, 0);
        for (int e = 0; e < _grown.Count; e++)
        {
            Vector2 ridge;
            if (_gabled[e])
            {
                AddGableFill(plan, e);
                continue;
            }

            ReadOnlySpan<Vector2> face = _skeleton.GetFace(e);
            _tops.Clear();
            for (int i = 0; i < face.Length; i++)
            {
                _tops.Add(face[i]);
                if (i == 1 && _gabled[_next[e]] && TryGetGable(_next[e], 0, out ridge))
                {
                    _tops.Add(ridge);
                }
            }

            if (_gabled[_previous[e]] && TryGetGable(_previous[e], 0, out ridge))
            {
                _tops.Add(ridge);
            }

            float eave = GetOverhang(roof, e) * _slope;
            _loop.Clear();
            for (int i = 0; i < _tops.Count; i++)
            {
                Vector2 before = _tops[(i + _tops.Count - 1) % _tops.Count];
                Vector2 after = _tops[(i + 1) % _tops.Count];
                Vector2 arrives = _tops[i] - before;
                Vector2 leaves = after - _tops[i];
                if (arrives.LengthSquared() < 1e-6f || MathF.Abs(PlanGeometry.Cross(arrives, leaves)) < 1e-4f * arrives.Length() * MathF.Max(leaves.Length(), 0.001f))
                {
                    continue;
                }

                float height = (_skeleton.GetDistance(e, _tops[i]) * _slope) - eave;
                Ridge = MathF.Max(Ridge, height);
                _loop.Add(new Vector3(_tops[i].X, _base + height, _tops[i].Y));
            }

            AddSide(down);
        }
    }

    private void ChooseGables(PlanRoof roof, string what, List<string> problems)
    {
        _gabled.Clear();
        for (int e = 0; e < _grown.Count; e++)
        {
            _gabled.Add(false);
        }

        for (int e = 0; e < _grown.Count; e++)
        {
            bool told = roof.Kind == RoofKindType.Gable && roof.Gables.Contains(_walls[e]);
            bool wanted = told || _abuts[e];
            if (!wanted && roof.Kind == RoofKindType.Gable && roof.Gables.Count == 0)
            {
                float length = Vector2.Distance(_grown[e], _grown[_next[e]]) - 0.01f;
                float before = Vector2.Distance(_grown[_previous[e]], _grown[e]);
                float after = Vector2.Distance(_grown[_next[e]], _grown[_next[_next[e]]]);
                wanted = length < before && length < after;
            }

            if (!wanted || _gabled[_previous[e]] || _gabled[_next[e]])
            {
                continue;
            }

            Vector2 ridge;
            if (_skeleton.GetFace(e).Length == 3 && TryGetGable(e, 0, out ridge))
            {
                _gabled[e] = true;
                GabledWalls.Add(_walls[e]);
            }
            else if (told)
            {
                string wall = _walls[e].ToString(CultureInfo.InvariantCulture);
                problems.Add("its wall " + wall + " cannot end in a gable under " + what + "; it keeps its hip.");
            }
        }
    }

    // Where the ridge between the edge's two neighbours comes over the line that far inwards of the edge.
    private bool TryGetGable(int edge, float inwards, out Vector2 ridge)
    {
        int before = _previous[edge];
        int after = _next[edge];
        Vector2 normal = _skeleton.GetNormal(edge);
        Vector2 between = _skeleton.GetNormal(before) - _skeleton.GetNormal(after);
        float across = PlanGeometry.Cross(between, normal);
        ridge = Vector2.Zero;
        if (MathF.Abs(across) < 1e-4f)
        {
            return false;
        }

        float first = Vector2.Dot(_skeleton.GetNormal(before), _grown[before]) - Vector2.Dot(_skeleton.GetNormal(after), _grown[after]);
        float second = Vector2.Dot(normal, _grown[edge]) + inwards;
        ridge = new Vector2(((first * normal.Y) - (second * between.Y)) / across, ((second * between.X) - (first * normal.X)) / across);
        Vector2 start = _grown[edge];
        Vector2 along = _grown[after] - start;
        float share = Vector2.Dot(ridge - start, along) / along.LengthSquared();
        return share > 0.02f && share < 0.98f;
    }

    private void AddGableFill(BuildingPlan plan, int edge)
    {
        if (_abuts[edge])
        {
            return;
        }

        float inwards = Vector2.Dot(_points[edge] - _grown[edge], _skeleton.GetNormal(edge));
        Vector2 ridge;
        if (!TryGetGable(edge, inwards, out ridge))
        {
            return;
        }

        Vector2 start = _points[edge];
        Vector2 end = _points[_next[edge]];
        Vector2 along = end - start;
        float peak = Vector2.Dot(ridge - start, along) / along.LengthSquared();
        float before = GetUnder(_previous[edge], start);
        float after = GetUnder(_next[edge], end);
        float top = GetUnder(_previous[edge], ridge);
        if (top < 0.01f)
        {
            return;
        }

        _tops.Clear();
        AddFoot(0, before, peak, top);
        _tops.Add(new Vector2(peak, top));
        AddFoot(1, after, peak, top);
        Fill(plan, edge);
    }

    // The gable's foot at an end of its wall, or where the roof's underside comes over the wall's top.
    private void AddFoot(float share, float height, float peak, float top)
    {
        if (height >= 0)
        {
            _tops.Add(new Vector2(share, height));
            return;
        }

        float part = -height / (top - height);
        float at = share + ((peak - share) * part);
        _tops.Add(new Vector2(at, 0));
    }

    // How high the roof's underside is over the walls' tops at the point, by the side of the edge.
    private float GetUnder(int edge, Vector2 point)
    {
        float eave = Vector2.Dot(_points[edge] - _grown[edge], _skeleton.GetNormal(edge)) * _slope;
        return (_skeleton.GetDistance(edge, point) * _slope) - eave - _drop;
    }
}

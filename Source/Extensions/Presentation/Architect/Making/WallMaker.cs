using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Presentation.Architect.Making;

/// <summary>
/// Makes a wall already open, with no Booleans: the wall is split along its length at each opening's sides into plain blocks, with a
/// block under an opening that does not stand on the floor and one over an opening that does not reach the top, and a small piece in
/// each shaped corner, built from its outline's segments. An arc's blocks are split again at each of its pieces. Each block is its own
/// closed shell of one solid, in the building's space.
/// </summary>
public sealed class WallMaker
{
    /// <summary>The narrowest block kept beside an opening, and how near an opening may come to a mitred end.</summary>
    public const float Margin = 0.02f;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly Vector3[] _loop = new Vector3[CornerOutline.Segments + 2];
    private readonly Vector2[] _outline = new Vector2[CornerOutline.Segments + 1];
    private readonly List<OpeningShape> _sorted = new List<OpeningShape>();

    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<float> _alongs = new List<float>();
    private readonly List<Vector2> _lefts = new List<Vector2>();
    private readonly List<Vector2> _rights = new List<Vector2>();

    private float _half;
    private float _length;
    private float _level;

    /// <summary>
    /// Resolves an opening to the shape cut: its size (the fitting's when it gives one), its bottom and top by its anchor, held inside
    /// the wall's height, and its corners in metres, each a share of half the smaller side, made smaller where two would overlap.
    /// </summary>
    public static OpeningShape Resolve(PlanOpening opening, float width, float height, OpeningCorner[] corners, float wallHeight)
    {
        OpeningShape shape = new OpeningShape();
        shape.Id = opening.Id;
        shape.Wall = opening.Wall;
        shape.Along = opening.Along;
        shape.Width = width;
        float bottom = 0;
        if (opening.Anchor == OpeningAnchorType.Top)
        {
            bottom = wallHeight - height;
        }
        else if (opening.Anchor == OpeningAnchorType.Free)
        {
            bottom = opening.Lift;
        }

        bottom = Math.Clamp(bottom, 0, wallHeight);
        float top = Math.Min(bottom + height, wallHeight);
        shape.Bottom = bottom;
        shape.Top = top;
        float tall = top - bottom;
        float unit = Math.Min(width, tall) / 2;
        for (int i = 0; i < PlanOpening.CornerCount; i++)
        {
            OpeningCorner corner = corners[i];
            corner.Across = Math.Max(0, corner.Across) * unit;
            corner.Up = Math.Max(0, corner.Up) * unit;
            shape.SetCorner(i, corner);
        }

        FitPair(ref shape, 0, 1, width, true);
        FitPair(ref shape, 3, 2, width, true);
        FitPair(ref shape, 0, 3, tall, false);
        FitPair(ref shape, 1, 2, tall, false);
        return shape;
    }

    /// <summary>The wall's solid with its openings cut, or null for a wall of no length; what could not be cut is told in <paramref name="problems"/>.</summary>
    public Solid? Make(BuildingPlan plan, PlanStorey storey, PlanWall wall, ReadOnlySpan<OpeningShape> openings, List<string> problems)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return null;
        }

        _alongs.Clear();
        float walked = 0;
        _alongs.Add(0);
        for (int i = 1; i < _path.Count; i++)
        {
            walked += Vector2.Distance(_path[i - 1], _path[i]);
            _alongs.Add(walked);
        }

        _length = walked;
        if (_length < 1e-4f)
        {
            return null;
        }

        _half = plan.GetThickness(wall) / 2;
        _level = storey.Level;
        PlanGeometry.GetSides(plan, storey, wall, _path, _lefts, _rights);
        float height = BuildingPlan.GetHeight(storey, wall);

        // A cut across the wall must stay clear of where a mitre bends its ends.
        int last = _path.Count - 1;
        Vector2 firstWay = GetWay(0);
        Vector2 lastWay = GetWay(last - 1);
        float startLeftAlong = Vector2.Dot(_lefts[0] - _path[0], firstWay);
        float startRightAlong = Vector2.Dot(_rights[0] - _path[0], firstWay);
        float endLeftAlong = _length + Vector2.Dot(_lefts[last] - _path[last], lastWay);
        float endRightAlong = _length + Vector2.Dot(_rights[last] - _path[last], lastWay);
        float firstClear = Math.Max(Math.Max(startLeftAlong, startRightAlong), 0) + Margin;
        float lastClear = Math.Min(Math.Min(endLeftAlong, endRightAlong), _length) - Margin;
        Sort(openings);
        _shells.Clear();
        float cursor = 0;
        for (int i = 0; i < _sorted.Count; i++)
        {
            OpeningShape opening = _sorted[i];
            float from = opening.Along - (opening.Width / 2);
            float to = opening.Along + (opening.Width / 2);
            if (from < firstClear || to > lastClear)
            {
                problems.Add("its opening " + opening.Id + " does not fit in its wall " + wall.Id + " clear of the corners.");
                continue;
            }

            if (from < cursor + Margin && cursor > 0)
            {
                problems.Add("its opening " + opening.Id + " overlaps another in its wall " + wall.Id + ".");
                continue;
            }

            AddBlock(cursor, from, 0, height);
            if (opening.Bottom > Margin)
            {
                AddBlock(from, to, 0, opening.Bottom);
            }

            if (opening.Top < height - Margin)
            {
                AddBlock(from, to, opening.Top, height);
            }

            AddCorners(in opening, from, to);
            cursor = to;
        }

        AddBlock(cursor, _length, 0, height);
        Solid? solid = _shells.Build();
        if (solid is null && _shells.Problem.Length > 0)
        {
            problems.Add("its wall " + wall.Id + " makes no solid: " + _shells.Problem);
        }

        return solid;
    }

    // Two corners on one side of an opening share its length: made smaller together when they would overlap.
    private static void FitPair(ref OpeningShape shape, int first, int second, float length, bool across)
    {
        OpeningCorner a = shape.GetCorner(first);
        OpeningCorner b = shape.GetCorner(second);
        float sum = a.Up + b.Up;
        if (across)
        {
            sum = a.Across + b.Across;
        }

        if (sum <= length || sum <= 0)
        {
            return;
        }

        float scale = length / sum;
        if (across)
        {
            a.Across *= scale;
            b.Across *= scale;
        }
        else
        {
            a.Up *= scale;
            b.Up *= scale;
        }

        shape.SetCorner(first, a);
        shape.SetCorner(second, b);
    }

    private void Sort(ReadOnlySpan<OpeningShape> openings)
    {
        _sorted.Clear();
        for (int i = 0; i < openings.Length; i++)
        {
            int at = _sorted.Count;
            while (at > 0 && _sorted[at - 1].Along > openings[i].Along)
            {
                at--;
            }

            _sorted.Insert(at, openings[i]);
        }
    }

    // A block of the wall from one place along it to another, between two heights above the floor: one prism for each piece of the
    // centre line it runs along.
    private void AddBlock(float from, float to, float bottom, float top)
    {
        if (to - from < Margin || top - bottom < 1e-4f)
        {
            return;
        }

        Vector3 up = new Vector3(0, top - bottom, 0);
        float y = _level + bottom;
        for (int piece = 0; piece < _path.Count - 1; piece++)
        {
            float pieceFrom = Math.Max(from, _alongs[piece]);
            float pieceTo = Math.Min(to, _alongs[piece + 1]);
            if (pieceTo - pieceFrom < 1e-5f)
            {
                continue;
            }

            Vector2 fromLeft = SideAt(pieceFrom, piece, true);
            Vector2 toLeft = SideAt(pieceTo, piece, true);
            Vector2 toRight = SideAt(pieceTo, piece, false);
            Vector2 fromRight = SideAt(pieceFrom, piece, false);
            _loop[0] = new Vector3(fromLeft.X, y, fromLeft.Y);
            _loop[1] = new Vector3(toLeft.X, y, toLeft.Y);
            _loop[2] = new Vector3(toRight.X, y, toRight.Y);
            _loop[3] = new Vector3(fromRight.X, y, fromRight.Y);
            ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, 4);
            _shells.AddPrism(loop, up);
        }
    }

    // The way the piece of the centre line runs.
    private Vector2 GetWay(int piece)
    {
        Vector2 run = _path[piece + 1] - _path[piece];
        float length = run.Length();
        if (length < 1e-6f)
        {
            return Vector2.UnitX;
        }

        return run / length;
    }

    // The piece of the centre line the distance along the wall falls in.
    private int FindPiece(float along)
    {
        int piece = 0;
        while (piece < _path.Count - 2 && along > _alongs[piece + 1])
        {
            piece++;
        }

        return piece;
    }

    // A point of the wall's left or right side the distance along it on the piece: where the pieces' sides meet at their ends, else
    // the piece's side.
    private Vector2 SideAt(float along, int piece, bool left)
    {
        if (along <= _alongs[piece] + 1e-5f)
        {
            if (left)
            {
                return _lefts[piece];
            }

            return _rights[piece];
        }

        if (along >= _alongs[piece + 1] - 1e-5f)
        {
            if (left)
            {
                return _lefts[piece + 1];
            }

            return _rights[piece + 1];
        }

        Vector2 way = GetWay(piece);
        Vector2 side = PlanGeometry.Left(way) * _half;
        if (!left)
        {
            side = -side;
        }

        return _path[piece] + (way * (along - _alongs[piece])) + side;
    }

    // The material left in each shaped corner of the hole: the corner itself and its outline, made across the wall's thickness.
    private void AddCorners(in OpeningShape opening, float from, float to)
    {
        for (int corner = 0; corner < PlanOpening.CornerCount; corner++)
        {
            OpeningCorner shape = opening.GetCorner(corner);
            if (shape.IsSquare)
            {
                continue;
            }

            float cornerAlong = from;
            float inwardAlong = 1;
            if (corner == 1 || corner == 2)
            {
                cornerAlong = to;
                inwardAlong = -1;
            }

            float cornerHeight = opening.Top;
            float inwardUp = -1;
            if (corner >= 2)
            {
                cornerHeight = opening.Bottom;
                inwardUp = 1;
            }

            int count = CornerOutline.Write(shape.Profile, shape.Amount, _outline);
            Vector3 back = Place(cornerAlong, cornerHeight);
            _loop[0] = back;
            for (int i = 0; i < count; i++)
            {
                Vector2 point = _outline[i];
                float along = cornerAlong + (inwardAlong * point.X * shape.Across);
                float up = cornerHeight + (inwardUp * point.Y * shape.Up);
                _loop[i + 1] = Place(along, up);
            }

            ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, count + 1);
            int piece = FindPiece(cornerAlong);
            Vector2 way = GetWay(piece);
            Vector2 across = PlanGeometry.Left(way) * (_half * 2);
            Vector3 through = new Vector3(across.X, 0, across.Y);
            _shells.AddPrism(loop, through);
        }
    }

    // A point on the wall's right side, along it and above its floor.
    private Vector3 Place(float along, float up)
    {
        int piece = FindPiece(along);
        Vector2 way = GetWay(piece);
        Vector2 side = PlanGeometry.Left(way) * _half;
        Vector2 flat = _path[piece] + (way * (along - _alongs[piece])) - side;
        return new Vector3(flat.X, _level + up, flat.Y);
    }
}

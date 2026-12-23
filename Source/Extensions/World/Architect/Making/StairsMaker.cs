using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Makes the solids of a stair from its <see cref="StairsLayout"/> (a block a tread down to the floor, or plates on stringers, posts and
/// a spiral's pole; and the ramp through its steps that is its body, as steps are too coarse for paths) and of railings: a post at the ends of each line and between them, a bar along the top and one halfway.
/// </summary>
public sealed class StairsMaker
{
    private const float Post = 0.05f;
    private const float PostsApart = 1.2f;
    private const float LandingPlate = 0.15f;
    private const float LandingPost = 0.1f;
    private const float StringerDepth = 0.25f;
    private const int PoleSides = 12;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly Vector3[] _loop = new Vector3[PoleSides];

    /// <summary>Why the solid made last is none; empty when it is one.</summary>
    public string Problem
    {
        get
        {
            return _shells.Problem;
        }
    }

    /// <summary>The stair standing on a floor at the height.</summary>
    public Solid? Make(StairsLayout layout, float floor)
    {
        _shells.Clear();
        bool spiral = layout.Stairs.Kind == StairsKindType.Spiral;
        bool open = layout.Stairs.Open || spiral;
        for (int i = 0; i < layout.TreadCount; i++)
        {
            float top = layout.GetTop(i);
            float thickness = top;
            if (open)
            {
                thickness = StairsLayout.Plate;
                if (layout.IsLanding(i))
                {
                    thickness = MathF.Min(LandingPlate, top);
                    AddLandingPosts(layout.GetTread(i), floor, top - thickness);
                }
            }

            ReadOnlySpan<Vector2> tread = layout.GetTread(i);
            for (int p = 0; p < tread.Length; p++)
            {
                _loop[p] = new Vector3(tread[p].X, floor + top - thickness, tread[p].Y);
            }

            ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, tread.Length);
            _shells.AddPrism(loop, new Vector3(0, thickness, 0));
        }

        if (spiral)
        {
            AddPole(new Vector2(layout.Stairs.X, layout.Stairs.Z), floor, layout.Climb + StairsLayout.GuardHeight);
        }
        else if (open)
        {
            AddStringers(layout, floor);
        }

        return _shells.Build();
    }

    /// <summary>What one walks on: a ramp up its runs, filled down to the floor under a stair that is a block.</summary>
    public Solid? MakeRamp(StairsLayout layout, float floor)
    {
        _shells.Clear();
        bool open = layout.Stairs.Open || layout.Stairs.Kind == StairsKindType.Spiral;
        float thickness = 0.3f;
        if (!open)
        {
            thickness += layout.Rise * 2;
        }

        for (int i = 0; i < layout.TreadCount; i++)
        {
            ReadOnlySpan<Vector2> tread = layout.GetTread(i);
            float lowest = float.MaxValue;
            for (int p = 0; p < tread.Length; p++)
            {
                float height = layout.GetWalked(i, p);
                lowest = MathF.Min(lowest, height);
                _loop[p] = new Vector3(tread[p].X, floor + height, tread[p].Y);
            }

            // A tread of more than one plane is a fan of triangles about its first corner.
            Vector3 down = new Vector3(0, -thickness, 0);
            bool flat = tread.Length == 4 && MathF.Abs(_loop[0].Y - _loop[1].Y + _loop[2].Y - _loop[3].Y) < 0.001f;
            if (flat || layout.IsLanding(i))
            {
                ReadOnlySpan<Vector3> whole = new ReadOnlySpan<Vector3>(_loop, 0, tread.Length);
                _shells.AddPrism(whole, down);
            }
            else
            {
                Vector3 first = _loop[0];
                for (int p = 1; p + 1 < tread.Length; p++)
                {
                    _loop[p - 1] = first;
                    ReadOnlySpan<Vector3> part = new ReadOnlySpan<Vector3>(_loop, p - 1, 3);
                    _shells.AddPrism(part, down);
                }
            }

            if (open || lowest < 0.02f)
            {
                continue;
            }

            for (int p = 0; p < tread.Length; p++)
            {
                _loop[p] = new Vector3(tread[p].X, floor, tread[p].Y);
            }

            ReadOnlySpan<Vector3> foot = new ReadOnlySpan<Vector3>(_loop, 0, tread.Length);
            _shells.AddPrism(foot, new Vector3(0, lowest, 0));
        }

        return _shells.Build();
    }

    /// <summary>The railing along the lines, over a floor at the height; null when there are none.</summary>
    public Solid? MakeRail(List<RailLine> lines, float floor)
    {
        _shells.Clear();
        for (int i = 0; i < lines.Count; i++)
        {
            RailLine line = lines[i];
            Vector3 from = line.From + new Vector3(0, floor, 0);
            Vector3 to = line.To + new Vector3(0, floor, 0);
            Vector3 top = new Vector3(0, line.Height - Post, 0);
            Vector3 middle = new Vector3(0, (line.Height - Post) / 2, 0);
            AddBar(from + top, to + top);
            AddBar(from + middle, to + middle);
            Vector2 across = new Vector2(to.X - from.X, to.Z - from.Z);
            float length = across.Length();
            int gaps = Math.Max(1, (int)MathF.Ceiling(length / PostsApart));
            for (int p = 0; p <= gaps; p++)
            {
                Vector3 at = Vector3.Lerp(from, to, p / (float)gaps);
                at.Y -= line.Drop;
                AddPost(at, line.Height + line.Drop - (Post / 2), across / length);
            }
        }

        return _shells.Build();
    }

    // A bar's square end, carried along the line.
    private void AddBar(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        Vector2 across = Vector2.Normalize(new Vector2(way.X, way.Z));
        Vector2 side = PlanGeometry.Left(across) * (Post / 2);
        _loop[0] = from + new Vector3(side.X, 0, side.Y);
        _loop[1] = from - new Vector3(side.X, 0, side.Y);
        _loop[2] = _loop[1] + new Vector3(0, Post, 0);
        _loop[3] = _loop[0] + new Vector3(0, Post, 0);
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, 4);
        _shells.AddPrism(loop, way);
    }

    private void AddPost(Vector3 foot, float height, Vector2 way)
    {
        AddSquare(new Vector2(foot.X, foot.Z), way * (Post / 2), foot.Y, height);
    }

    private void AddSquare(Vector2 middle, Vector2 half, float bottom, float height)
    {
        Vector2 side = PlanGeometry.Left(half);
        Vector2 a = middle + half + side;
        Vector2 b = middle - half + side;
        Vector2 c = middle - half - side;
        Vector2 d = middle + half - side;
        _loop[0] = new Vector3(a.X, bottom, a.Y);
        _loop[1] = new Vector3(b.X, bottom, b.Y);
        _loop[2] = new Vector3(c.X, bottom, c.Y);
        _loop[3] = new Vector3(d.X, bottom, d.Y);
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, 4);
        _shells.AddPrism(loop, new Vector3(0, height, 0));
    }

    private void AddLandingPosts(ReadOnlySpan<Vector2> landing, float floor, float height)
    {
        int count = landing.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 corner = landing[i];
            Vector2 before = Vector2.Normalize(landing[(i + count - 1) % count] - corner);
            Vector2 after = Vector2.Normalize(landing[(i + 1) % count] - corner);
            Vector2 middle = corner + ((before + after) * (LandingPost / 2));
            AddSquare(middle, after * (LandingPost / 2), floor, height);
        }
    }

    // Under both sides of each straight run, a beam from its first step to its last.
    private void AddStringers(StairsLayout layout, float floor)
    {
        int count = layout.TreadCount;
        int start = 0;
        for (int i = 0; i <= count; i++)
        {
            bool ends = i == count || layout.IsLanding(i) || layout.GetTread(i).Length != 4;
            if (!ends && i > start)
            {
                Vector3 step = layout.Walkline[i] - layout.Walkline[i - 1];
                Vector3 first = layout.Walkline[start + 1] - layout.Walkline[start];
                ends = Vector3.DistanceSquared(step, first) > 1e-4f;
            }

            if (!ends)
            {
                continue;
            }

            if (i - start >= 2)
            {
                AddRunStringers(layout, floor, start, i - 1);
            }

            start = i;
            if (i < count && (layout.IsLanding(i) || layout.GetTread(i).Length != 4))
            {
                start = i + 1;
            }
        }
    }

    private void AddRunStringers(StairsLayout layout, float floor, int first, int last)
    {
        Vector3 from = layout.Walkline[first];
        Vector3 to = layout.Walkline[last];
        Vector2 way = Vector2.Normalize(new Vector2(to.X - from.X, to.Z - from.Z));
        Vector2 half = way * (layout.Tread / 2);
        Vector2 side = PlanGeometry.Left(way);
        float under = floor - StairsLayout.Plate;
        Vector2 low = new Vector2(from.X, from.Z) - half;
        Vector2 high = new Vector2(to.X, to.Z) + half;
        float edge = layout.Stairs.Width / 2;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 outside = side * (s * edge);
            Vector2 inward = side * (-s * Post);
            Vector2 a = low + outside;
            Vector2 b = high + outside;
            float bottom = MathF.Max(under + from.Y - StringerDepth, floor - Post);
            _loop[0] = new Vector3(a.X, bottom, a.Y);
            _loop[1] = new Vector3(b.X, under + to.Y - StringerDepth, b.Y);
            _loop[2] = new Vector3(b.X, under + to.Y, b.Y);
            _loop[3] = new Vector3(a.X, under + from.Y, a.Y);
            ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, 4);
            _shells.AddPrism(loop, new Vector3(inward.X, 0, inward.Y));
        }
    }

    private void AddPole(Vector2 middle, float bottom, float height)
    {
        for (int i = 0; i < PoleSides; i++)
        {
            float angle = MathF.Tau * i / PoleSides;
            Vector2 at = middle + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (StairsLayout.Pole + 0.01f));
            _loop[i] = new Vector3(at.X, bottom, at.Y);
        }

        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, PoleSides);
        _shells.AddPrism(loop, new Vector3(0, height, 0));
    }
}

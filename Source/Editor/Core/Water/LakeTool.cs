using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// Makes a lake: a click in a hollow fills it, its shore found from the ground, and a drag of the press or of its arrow moves the level
/// and the shore with it. Where the water would run out a click is the first corner of an outline, whose basin is dug.
/// </summary>
public sealed class LakeTool : WaterTool
{
    private readonly HollowFill _fill = new HollowFill();
    private readonly List<Vector3> _shore = new List<Vector3>();
    private Vector3 _deepest;
    private bool _isDug = true;

    public LakeTool()
        : base(WaterShapeType.Lake, WaterShape.DefaultLook)
    {
    }

    public override string Id
    {
        get { return "Water.Lake"; }
    }

    public override string Name
    {
        get { return "Lake"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Lake); }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.L); }
    }

    public override string Hint
    {
        get { return "Click in a hollow to fill it, and drag for the level; on open ground click round the shore. Drag a corner or the arrow, Delete takes a corner away, Esc ends the lake."; }
    }

    protected override string ShapeWord
    {
        get { return "lake"; }
    }

    protected override string PointsField
    {
        get { return "outline"; }
    }

    protected override bool IsOutline
    {
        get { return true; }
    }

    protected override int LeastPoints
    {
        get { return WaterShape.LeastCorners; }
    }

    protected override int MostPoints
    {
        get { return WaterShape.MostPoints; }
    }

    /// <summary>The lake's surface in square metres.</summary>
    public float Area
    {
        get
        {
            Span<Vector2> outline = stackalloc Vector2[Points.Count];
            CopyOutline(outline);
            return HollowFill.MeasureArea(outline);
        }
    }

    /// <summary>The metres of water where the ground is lowest, or as deep as its basin is dug.</summary>
    public float Deepest
    {
        get
        {
            TerrainTable? ground = Mode.Ground.Table;
            if (Settings.Carves || ground is null || Points.Count < LeastPoints)
            {
                return (float)Settings.BasinDepth;
            }

            return MathF.Max(Level - FindDeepest(ground).Y, 0);
        }
    }

    protected override LandscapePoint MakePoint(Vector3 place)
    {
        LandscapePoint point = default;
        point.Place = place;
        if (Points.Count > 0)
        {
            point.Place.Y = Points[0].Place.Y;
        }

        return point;
    }

    /// <summary>A press with no lake in hand fills the hollow under it a little over the ground there, and holds the level.</summary>
    protected override bool Begin(in ToolBrush brush, out LandscapeHandleType held)
    {
        held = LandscapeHandleType.None;
        TerrainTable? ground = Mode.Ground.Table;
        if (Points.Count > 0 || ground is null || !brush.IsOnSurface)
        {
            return false;
        }

        Vector3 place = OnGround(brush.Point);
        if (!TryFill(ground, place, place.Y + (float)Settings.Raise))
        {
            return false;
        }

        _isDug = false;
        _deepest = place;
        ReplacePoints(CollectionsMarshal.AsSpan(_shore));
        _isDug = true;
        held = LandscapeHandleType.Level;
        return true;
    }

    /// <summary>Moves the level, and the shore with it where the ground makes it: a lake whose basin is dug keeps its outline.</summary>
    public override void SetLevel(float level)
    {
        TerrainTable? ground = Mode.Ground.Table;
        base.SetLevel(level);
        if (Settings.Carves || ground is null || Points.Count < LeastPoints)
        {
            return;
        }

        if (Held != LandscapeHandleType.Level)
        {
            _deepest = FindDeepest(ground);
        }

        if (TryFill(ground, _deepest, level))
        {
            ReplacePoints(CollectionsMarshal.AsSpan(_shore));
        }
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        bool isNew = Entity is null;
        base.PointerPressed(in brush);
        TerrainTable? ground = Mode.Ground.Table;
        if (!isNew && Held == LandscapeHandleType.Level && ground is not null)
        {
            _deepest = FindDeepest(ground);
        }
    }

    protected override bool TryFindPlace(in ToolBrush brush, out Vector3 place)
    {
        if (Points.Count > 0)
        {
            return Mode.TryPickLevel(Points[0].Place.Y, out place);
        }

        return base.TryFindPlace(in brush, out place);
    }

    protected override Vector3 FindOrigin()
    {
        Vector3 middle;
        TryFindMiddle(out middle);
        middle.X = (float)Round(middle.X);
        middle.Z = (float)Round(middle.Z);
        return middle;
    }

    protected override bool TryFindMiddle(out Vector3 middle)
    {
        middle = default;
        int count = Points.Count;
        if (count < LeastPoints)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            middle += Points[i].Place / count;
        }

        return true;
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = base.CreateRow();
        row["carve"] = _isDug;
        row["depth"] = Settings.BasinDepth;
        row["bank"] = Settings.Bank;
        row["heading"] = Settings.Heading;
        return row;
    }

    private bool TryFill(TerrainTable ground, Vector3 place, float level)
    {
        if (!_fill.Fill(ground, new Vector2(place.X, place.Z), level))
        {
            return false;
        }

        _shore.Clear();
        for (int i = 0; i < _fill.Outline.Count; i++)
        {
            Vector2 corner = _fill.Outline[i];
            _shore.Add(new Vector3(corner.X, level, corner.Y));
        }

        return true;
    }

    private Vector3 FindDeepest(TerrainTable ground)
    {
        Span<Vector2> outline = stackalloc Vector2[Points.Count];
        CopyOutline(outline);
        return HollowFill.FindDeepest(ground, outline);
    }

    private void CopyOutline(Span<Vector2> outline)
    {
        for (int i = 0; i < outline.Length; i++)
        {
            Vector3 place = Points[i].Place;
            outline[i] = new Vector2(place.X, place.Z);
        }
    }
}

using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Landscape;

/// <summary>Draws an area: an outline inside which the ground is level, for a house or a square, or cut out, for a cellar.</summary>
public sealed class TerrainAreaTool : TerrainShapeTool
{
    public TerrainAreaTool()
        : base(false)
    {
    }

    public override string Id
    {
        get { return "Terrain.Area"; }
    }

    public override string Name
    {
        get { return "Area"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Area); }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.Z); }
    }

    public override string Hint
    {
        get { return "Click round a place to level it, or on its edge to put a corner in; drag a corner to move it, Delete takes it away, Esc ends the area."; }
    }

    public override string Kind
    {
        get { return TerrainDocument.AreaKind; }
    }

    protected override string PointsField
    {
        get { return "outline"; }
    }

    protected override string ShapeName
    {
        get { return "Area"; }
    }

    protected override bool IsOutline
    {
        get { return true; }
    }

    protected override int LeastPoints
    {
        get { return 3; }
    }

    protected override int MostPoints
    {
        get { return 64; }
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = CreateCommon();
        // The entity stands at the first corner, on the ground there: the area is level with it.
        row["height"] = 0;
        row["hole"] = Settings.IsHole;
        return row;
    }
}

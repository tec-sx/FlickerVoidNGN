using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;

namespace Straylight.Editor.Core.Landscape;

/// <summary>Draws a road: a band of the ground flat across, along a curve through its points, with banks that meet the ground.</summary>
public sealed class TerrainRoadTool : TerrainShapeTool
{
    public TerrainRoadTool()
        : base(true)
    {
    }

    public override string Id
    {
        get { return "Terrain.Road"; }
    }

    public override string Name
    {
        get { return "Road"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Road); }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.I); }
    }

    public override string Hint
    {
        get { return "Click along the way to lay a road, or on it to put a point in; drag a point to move it, Delete takes it away, Esc ends the road."; }
    }

    public override string Kind
    {
        get { return TerrainDocument.PathKind; }
    }

    protected override string PointsField
    {
        get { return "points"; }
    }

    protected override string ShapeName
    {
        get { return "Road"; }
    }

    protected override bool IsOutline
    {
        get { return false; }
    }

    protected override int LeastPoints
    {
        get { return 2; }
    }

    protected override int MostPoints
    {
        get { return 256; }
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = CreateCommon();
        row["width"] = Settings.Width;
        return row;
    }

    protected override void DrawEdges(OverlayBuilder overlay)
    {
        float half = (float)Settings.Width / 2;
        float reach = half + (float)Settings.Bank;
        for (int i = 0; i + 1 < Points.Count; i++)
        {
            Vector3 from = FindAside(i);
            Vector3 to = FindAside(i + 1);
            for (int side = -1; side <= 1; side += 2)
            {
                LandscapeMarks.AddDraped(overlay, Mode, Points[i] + (from * half * side), Points[i + 1] + (to * half * side), LandscapeMarks.Guide, OverlayLines.Thin);
                LandscapeMarks.AddDraped(overlay, Mode, Points[i] + (from * reach * side), Points[i + 1] + (to * reach * side), LandscapeMarks.Guide, OverlayLines.Thin, true);
            }
        }
    }

    // Across the road at a point, level, half way between the lines that meet there.
    private Vector3 FindAside(int index)
    {
        int before = Math.Max(index - 1, 0);
        int after = Math.Min(index + 1, Points.Count - 1);
        Vector3 way = Points[after] - Points[before];
        Vector3 aside = new Vector3(-way.Z, 0, way.X);
        if (aside.LengthSquared() < 1e-6f)
        {
            return Vector3.Zero;
        }

        return Vector3.Normalize(aside);
    }
}

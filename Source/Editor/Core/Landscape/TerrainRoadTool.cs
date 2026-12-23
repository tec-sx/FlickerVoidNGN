using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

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
        get { return "Click along the way, or on the road for a point between; drag a point, with Shift up and down, or an end of its bar for the width. Delete takes it away, Esc ends the road."; }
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

    protected override float BankWidth
    {
        get { return (float)Settings.Bank; }
    }

    protected override JsonObject CreateRow()
    {
        JsonObject row = CreateCommon();
        row["width"] = Settings.Width;
        return row;
    }

    protected override LandscapePoint MakePoint(Vector3 place)
    {
        LandscapePoint point = default;
        point.Place = place;
        point.Width = (float)Settings.Width;
        return point;
    }

    protected override void ReadSizes(JsonObject row, Span<LandscapePoint> points)
    {
        float width = (float)ReadNumber("width", 4);
        JsonArray? widths = row["widths"] as JsonArray;
        for (int i = 0; i < points.Length; i++)
        {
            points[i].Width = width;
            if (widths is not null && widths.Count == points.Length)
            {
                points[i].Width = (float)double.Parse(widths[i]!.ToJsonString(), CultureInfo.InvariantCulture);
            }
        }
    }

    // One width for a road that is as wide all along, else one a point.
    protected override void WriteSizes(JsonObject row, ReadOnlySpan<LandscapePoint> points)
    {
        bool isSame = true;
        JsonArray widths = new JsonArray();
        for (int i = 0; i < points.Length; i++)
        {
            isSame = isSame && points[i].Width == points[0].Width;
            widths.Add(Round(points[i].Width));
        }

        row["width"] = Round(points[0].Width);
        row.Remove("widths");
        if (!isSame)
        {
            row["widths"] = widths;
        }
    }
}

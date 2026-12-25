using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>Draws an area by its outline, which the plants in hand fill by their rules.</summary>
public sealed class FoliageAreaTool : LandscapePointsTool
{
    private const int MostSeed = 9999;

    private readonly FoliageToolSettings _settings;
    private readonly Random _random = new Random();

    public FoliageAreaTool(FoliageToolSettings settings)
    {
        _settings = settings;
    }

    public override string Id
    {
        get { return "Foliage.Area"; }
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
        get { return new KeyChord(ViewportKey.H); }
    }

    public override string Hint
    {
        get { return "Click round a place to fill it with the plants in hand; drag a corner to move it, Delete takes it away, Esc ends the area."; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string Kind
    {
        get { return FoliageDocument.AreaKind; }
    }

    protected override string PointsField
    {
        get { return "outline"; }
    }

    protected override string ShapeName
    {
        get { return "Plants"; }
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

    public override string? FindProblem(LandscapeMode mode)
    {
        return FoliageTools.FindProblem(mode);
    }

    // A box or a disc has no corners to draw; the inspector edits those.
    public override bool Edits(SceneEntity entity)
    {
        JsonObject? row = entity.Entry[Kind] as JsonObject;
        return row is not null && row[PointsField] is not null;
    }

    public override void Chosen(LandscapeMode mode)
    {
        _settings.Show(mode, FoliageToolType.Area, null, null);
        base.Chosen(mode);
        _settings.Show(mode, FoliageToolType.Area, this, null);
    }

    public override void Update(in ToolBrush brush)
    {
        _settings.DrawPicture();
        base.Update(in brush);
    }

    /// <summary>Gives the area in hand these plants.</summary>
    public void WritePlants(IReadOnlyList<PlantRule> rules)
    {
        if (Entity is not null)
        {
            JsonArray plants = FoliageDocument.Write(rules);
            WriteField("plants", plants);
        }
    }

    protected override JsonObject CreateRow()
    {
        PlantRule[] rules = _settings.GetRules();
        JsonObject row = new JsonObject();
        row["shape"] = "outline";
        row["height"] = 40;
        row["seed"] = _random.Next(MostSeed);
        row["plants"] = FoliageDocument.Write(rules);
        return row;
    }

    protected override void Told()
    {
        _settings.ReadArea();
    }
}

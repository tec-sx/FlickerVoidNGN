using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>Stands one plant where the ground is clicked, on whatever ground; a drag before the release turns it to the pointer, and the wheel with Ctrl sizes the next.</summary>
public sealed class FoliageSingleTool : LandscapeTool
{
    private const float LeastScale = 0.25f;
    private const float MostScale = 4;
    private const float ScaleStep = 1.05f;
    private const int Variants = 4;

    private readonly FoliageToolSettings _settings;
    private readonly Random _random = new Random();
    private LandscapeMode? _mode;
    private Vector3 _place;
    private int _entry;
    private int _variant;
    private float _turn;
    private bool _onBody;

    public FoliageSingleTool(FoliageToolSettings settings)
    {
        _settings = settings;
    }

    public override string Id
    {
        get { return "Foliage.Single"; }
    }

    public override string Name
    {
        get { return "Single"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.TreePine); }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.G); }
    }

    public override string Hint
    {
        get { return "Click to stand one plant; drag before letting go to turn it, Ctrl+wheel sizes the next."; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        return FoliageTools.FindProblem(mode);
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        _settings.Show(mode, FoliageToolType.Single, null, null);
    }

    public override void Left()
    {
        _mode!.Plants.End();
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        FoliagePlantChoice? plant = _settings.Active;
        FoliageDocument plants = _mode!.Plants;
        FoliageExtension? extension = plants.Extension;
        if (plant is null || extension is null)
        {
            return;
        }

        PlantRule[] rules = new PlantRule[] { plant.Rule };
        int[] entries = new int[1];
        string problem;
        if (plants.Prepare(rules, entries, out problem) is null)
        {
            return;
        }

        Vector3 normal;
        if (!extension.Brush.TryFindGround(brush.Point.X, brush.Point.Z, brush.Point.Y, 0, out _place, out normal, out _onBody))
        {
            return;
        }

        _entry = entries[0];
        _variant = _random.Next(Variants);
        _turn = float.DegreesToRadians((float)_settings.SingleTurn);
        if (_settings.TurnsAtRandom)
        {
            _turn = _random.NextSingle() * MathF.Tau;
        }

        plants.Begin("Plant " + plant.Name);
        plants.Touch(_place.X, _place.Z, 0);
        Stand();
    }

    public override void Update(in ToolBrush brush)
    {
        _settings.DrawPicture();
        if (!_mode!.Plants.IsOpen || !brush.IsOnSurface || _mode.IsNearPress)
        {
            return;
        }

        Vector3 way = brush.Point - _place;
        float turn = MathF.Atan2(way.X, way.Z);
        if (MathF.Abs(turn - _turn) < 0.02f)
        {
            return;
        }

        _turn = turn;
        FoliageField? field = _mode.Plants.Field;
        FieldCopy taken;
        if (field is not null && _mode.Plants.Extension!.Brush.Take(field, _place.X, _place.Z, out taken))
        {
            Stand();
        }
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        if (_mode!.Plants.End())
        {
            _settings.Tell();
        }
    }

    public override bool Scroll(float notches, ChordModifiers modifiers)
    {
        double scale = _settings.SingleScale * Math.Pow(ScaleStep, notches);
        _settings.SingleScale = Math.Round(Math.Clamp(scale, LeastScale, MostScale), 2);
        return true;
    }

    public override bool Cancel()
    {
        if (!_mode!.Plants.IsOpen)
        {
            return false;
        }

        _mode.Plants.Cancel();
        return true;
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        FoliagePlantChoice? plant = _settings.Active;
        FoliageExtension? extension = _mode!.Plants.Extension;
        if (plant is null || extension is null || !brush.IsOnSurface)
        {
            return;
        }

        PlantRule rule = plant.Rule;
        float scale = (float)_settings.SingleScale;
        Vector3 foot = brush.Point;
        if (_mode.Plants.IsOpen)
        {
            foot = _place;
            overlay.AddLine(foot, brush.Point, LandscapeMarks.Guide, OverlayLines.Thin);
        }

        // How wide and how high it will stand.
        Vector3 top = foot + (Vector3.UnitY * extension.Brush.FindHeight(in rule) * scale);
        float radius = extension.Brush.FindRadius(in rule) * scale;
        LandscapeMarks.AddRing(overlay, foot, radius, LandscapeMarks.Hot);
        overlay.AddDashedLine(foot, top, LandscapeMarks.Guide, OverlayLines.Thin);
    }

    private void Stand()
    {
        FoliageField? field = _mode!.Plants.Field;
        if (field is not null)
        {
            _mode.Plants.Extension!.Brush.Place(field, _entry, _place, _turn, (float)_settings.SingleScale, _variant, _onBody);
        }
    }
}

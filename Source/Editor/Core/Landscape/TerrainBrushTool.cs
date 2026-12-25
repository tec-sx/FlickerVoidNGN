using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Brushes;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// A brush over the ground: it lays a stamp every quarter of its radius along the drag, each frame's seconds shared among them, so a
/// stroke comes to the same ground at any speed and frame rate.
/// </summary>
public sealed class TerrainBrushTool : LandscapeTool
{
    private const float Spacing = 0.25f;
    private const int MostStamps = 64;

    // What a click without a drag is worth.
    private const float ClickSeconds = 1f / 60;

    private readonly TerrainToolSettings _settings;
    private readonly TerrainToolType _type;
    private readonly string _name;
    private readonly string _icon;
    private readonly string _hint;
    private readonly KeyChord _key;
    private readonly TerrainStroke _stroke = new TerrainStroke();
    private LandscapeMode? _mode;
    private Vector2 _last;
    private uint _number;

    public TerrainBrushTool(TerrainToolSettings settings, TerrainToolType type, string name, string icon, KeyChord key, string hint)
    {
        _settings = settings;
        _type = type;
        _name = name;
        _icon = icon;
        _key = key;
        _hint = hint;
    }

    public TerrainToolSettings Settings
    {
        get { return _settings; }
    }

    public override string Id
    {
        get { return "Terrain." + _type; }
    }

    public override string Name
    {
        get { return _name; }
    }

    public override string Icon
    {
        get { return _icon; }
    }

    public override bool UsesBrush
    {
        get { return true; }
    }

    public override KeyChord DefaultKey
    {
        get { return _key; }
    }

    public override string Hint
    {
        get { return _hint; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        return TerrainTools.FindProblem(mode);
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        _settings.Show(mode, _type);
    }

    public override void Left()
    {
        _stroke.End();
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        if (_type == TerrainToolType.Level && (_settings.PicksOnPress || brush.IsInverted))
        {
            _settings.LevelHeight = Math.Round(brush.Point.Y, 2);
            if (brush.IsInverted)
            {
                return;
            }
        }

        _stroke.Begin(_mode!.Ground, _name + " ground");
        _last = new Vector2(brush.Point.X, brush.Point.Z);
        _number = 0;
        Lay(in brush, _last, ClickSeconds);
    }

    public override void Update(in ToolBrush brush)
    {
        if (!_stroke.IsOpen || !brush.IsOnSurface)
        {
            return;
        }

        Vector2 place = new Vector2(brush.Point.X, brush.Point.Z);
        float distance = Vector2.Distance(_last, place);
        float spacing = brush.Radius * Spacing;
        int stamps = Math.Clamp((int)MathF.Ceiling(distance / spacing), 1, MostStamps);
        float seconds = brush.Seconds / stamps;
        for (int i = 1; i <= stamps; i++)
        {
            Vector2 centre = Vector2.Lerp(_last, place, (float)i / stamps);
            Lay(in brush, centre, seconds);
        }

        _last = place;
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        _stroke.End();
    }

    public override bool Cancel()
    {
        if (!_stroke.IsOpen)
        {
            return false;
        }

        _stroke.Cancel();
        return true;
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        TerrainTable? table = _mode!.Ground.Table;
        if (_type != TerrainToolType.Paint || modifiers != ChordModifiers.None || table is null)
        {
            return false;
        }

        int layer = FindDigit(key) - 1;
        if (layer < 0 || layer >= table.Layers.Length)
        {
            return false;
        }

        _settings.Layer = layer;
        return true;
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        if (_type != TerrainToolType.Level || _settings.PicksOnPress && !brush.IsDown || !brush.IsOnSurface)
        {
            return;
        }

        // Where the ground will come to.
        float height = (float)_settings.LevelHeight;
        Vector3 target = new Vector3(brush.Point.X, height, brush.Point.Z);
        overlay.AddDashedLine(brush.Point, target, LandscapeMarks.Guide, OverlayLines.Thin);
        LandscapeMarks.AddRing(overlay, target, brush.Radius * (1 - brush.Falloff), LandscapeMarks.Guide);
    }

    private static int FindDigit(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.One:
                return 1;
            case ViewportKey.Two:
                return 2;
            case ViewportKey.Three:
                return 3;
            case ViewportKey.Four:
                return 4;
            case ViewportKey.Five:
                return 5;
            case ViewportKey.Six:
                return 6;
            case ViewportKey.Seven:
                return 7;
            case ViewportKey.Eight:
                return 8;
            case ViewportKey.Nine:
                return 9;
            default:
                return 0;
        }
    }

    private void Lay(in ToolBrush brush, Vector2 centre, float seconds)
    {
        TerrainTable? ground = _mode!.Ground.Table;
        if (ground is null)
        {
            return;
        }

        BrushStamp stamp = default;
        stamp.Centre = centre;
        stamp.Radius = brush.Radius;
        stamp.Strength = brush.Strength;
        stamp.Falloff = brush.Falloff;
        stamp.Seconds = seconds;
        stamp.IsInverted = brush.IsInverted != (_settings.Direction == 1);
        stamp.Number = _number;
        _number++;
        if (brush.IsSmoothing && _type < TerrainToolType.Hole)
        {
            _stroke.Touch(centre, brush.Radius, TerrainDataType.Heights);
            TerrainBrushes.Smooth(ground, in stamp);
            return;
        }

        _stroke.Touch(centre, brush.Radius, FindData());
        switch (_type)
        {
            case TerrainToolType.Raise:
                TerrainBrushes.Raise(ground, in stamp);
                break;
            case TerrainToolType.Smooth:
                TerrainBrushes.Smooth(ground, in stamp);
                break;
            case TerrainToolType.Level:
                TerrainBrushes.Level(ground, in stamp, (float)_settings.LevelHeight);
                break;
            case TerrainToolType.Noise:
                TerrainBrushes.Noise(ground, in stamp, (float)_settings.NoiseSize, _settings.NoiseSeed);
                break;
            case TerrainToolType.Terrace:
                TerrainBrushes.Terrace(ground, in stamp, (float)_settings.TerraceStep, (float)_settings.TerraceSharpness / 100);
                break;
            case TerrainToolType.Erode:
                TerrainBrushes.Erode(ground, in stamp);
                break;
            case TerrainToolType.Hole:
                TerrainBrushes.Hole(ground, in stamp);
                break;
            case TerrainToolType.Paint:
                TerrainBrushes.Paint(ground, in stamp, _settings.Layer);
                break;
            case TerrainToolType.Tone:
                TerrainBrushes.Tone(ground, in stamp, _settings.ToneColor);
                break;
            case TerrainToolType.Damp:
                TerrainBrushes.Damp(ground, in stamp);
                break;
        }
    }

    private TerrainDataType FindData()
    {
        switch (_type)
        {
            case TerrainToolType.Hole:
                return TerrainDataType.Cells;
            case TerrainToolType.Paint:
                return TerrainDataType.Control;
            case TerrainToolType.Tone:
            case TerrainToolType.Damp:
                return TerrainDataType.Tone;
            default:
                return TerrainDataType.Heights;
        }
    }
}

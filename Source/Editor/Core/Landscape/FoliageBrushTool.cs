using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// A brush over the plants: Paint lays those in hand as close as its strength, Erase takes them out and Thin leaves an even share. Each
/// goes over the drag in steps of a quarter of its radius, and holding it still changes nothing more.
/// </summary>
public sealed class FoliageBrushTool : LandscapeTool
{
    private const float Spacing = 0.25f;
    private const int MostStamps = 32;

    private readonly FoliageToolSettings _settings;
    private readonly FoliageToolType _type;
    private readonly string _icon;
    private readonly string _hint;
    private readonly KeyChord _key;
    private LandscapeMode? _mode;
    private PlantRule[] _rules = Array.Empty<PlantRule>();
    private int[] _entries = Array.Empty<int>();
    private Vector2 _last;

    public FoliageBrushTool(FoliageToolSettings settings, FoliageToolType type, string icon, KeyChord key, string hint)
    {
        _settings = settings;
        _type = type;
        _icon = icon;
        _key = key;
        _hint = hint;
    }

    public FoliageToolSettings Settings
    {
        get { return _settings; }
    }

    public override string Id
    {
        get { return "Foliage." + _type; }
    }

    public override string Name
    {
        get { return _type.ToString(); }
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
        return FoliageTools.FindProblem(mode);
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        _settings.Show(mode, _type, null, null);
    }

    public override void Left()
    {
        _mode!.Plants.End();
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        FoliageDocument plants = _mode!.Plants;
        _rules = _settings.GetRules();
        _entries = new int[_rules.Length];
        if (_type == FoliageToolType.Paint)
        {
            string problem;
            if (_rules.Length == 0 || plants.Prepare(_rules, _entries, out problem) is null)
            {
                return;
            }
        }
        else if (plants.Field is null)
        {
            return;
        }

        plants.Begin(Name + " plants");
        _last = new Vector2(brush.Point.X, brush.Point.Z);
        Lay(in brush, brush.Point);
    }

    public override void Update(in ToolBrush brush)
    {
        _settings.DrawPicture();
        if (!_mode!.Plants.IsOpen || !brush.IsOnSurface)
        {
            return;
        }

        Vector2 place = new Vector2(brush.Point.X, brush.Point.Z);
        float distance = Vector2.Distance(_last, place);
        if (distance == 0)
        {
            return;
        }

        int stamps = Math.Clamp((int)MathF.Ceiling(distance / (brush.Radius * Spacing)), 1, MostStamps);
        for (int i = 1; i <= stamps; i++)
        {
            Vector2 centre = Vector2.Lerp(_last, place, (float)i / stamps);
            float height = _mode.GetHeight(centre.X, centre.Y, brush.Point.Y);
            Vector3 point = new Vector3(centre.X, height, centre.Y);
            Lay(in brush, point);
        }

        _last = place;
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        if (_mode!.Plants.End())
        {
            _settings.Tell();
        }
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

    private void Lay(in ToolBrush brush, Vector3 point)
    {
        FoliageDocument plants = _mode!.Plants;
        FoliageField? field = plants.Field;
        FoliageExtension? extension = plants.Extension;
        if (field is null || extension is null)
        {
            return;
        }

        plants.Touch(point.X, point.Z, brush.Radius);
        if (_type == FoliageToolType.Paint && !brush.IsInverted)
        {
            for (int i = 0; i < _rules.Length; i++)
            {
                extension.Brush.Paint(field, in _rules[i], _entries[i], point, brush.Radius, brush.Strength, brush.Falloff, _settings.FollowsRules);
            }

            return;
        }

        // Erasing leaves nothing inside the ring.
        float strength = brush.Strength;
        float falloff = brush.Falloff;
        if (_type != FoliageToolType.Thin)
        {
            strength = 1;
            falloff = 0;
        }

        SceneEntity? entity = plants.FindEntity();
        PlantRule[] palette = plants.GetRules(entity);
        // Ctrl takes every plant while erasing, and those in hand while painting.
        if (_rules.Length == 0 || (brush.IsInverted && _type != FoliageToolType.Paint))
        {
            extension.Brush.Thin(field, palette, -1, point, brush.Radius, strength, falloff);
            return;
        }

        for (int i = 0; i < palette.Length; i++)
        {
            if (IsInHand(palette[i].Plant))
            {
                extension.Brush.Thin(field, palette, i, point, brush.Radius, strength, falloff);
            }
        }
    }

    private bool IsInHand(string plant)
    {
        for (int i = 0; i < _rules.Length; i++)
        {
            if (ResourcePath.Comparer.Equals(_rules[i].Plant, plant))
            {
                return true;
            }
        }

        return false;
    }
}

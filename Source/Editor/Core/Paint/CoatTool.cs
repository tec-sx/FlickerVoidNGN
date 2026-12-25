using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// A brush over the layers painted on things: Paint lays the layer in hand, Erase takes it away and Smooth evens it out. A press works on
/// the thing it began on alone, with a stamp every quarter of the brush along the drag that share each frame's seconds, so a stroke comes
/// to the same paint at any speed and frame rate.
/// </summary>
public sealed class CoatTool : ModeTool
{
    private const float Spacing = 0.25f;
    private const int MostStamps = 64;

    // What a click without a drag is worth.
    private const float ClickSeconds = 1f / 60;

    private readonly PaintToolSettings _settings;
    private readonly KeyBindings _bindings;
    private readonly CoatToolType _type;
    private readonly string _icon;
    private readonly KeyChord _key;
    private PaintMode? _mode;
    private Vector3 _last;

    public CoatTool(PaintToolSettings settings, KeyBindings bindings, CoatToolType type, string icon, KeyChord key)
    {
        _settings = settings;
        _bindings = bindings;
        _type = type;
        _icon = icon;
        _key = key;
    }

    public PaintToolSettings Settings
    {
        get { return _settings; }
    }

    public override string Id
    {
        get { return "Coat." + _type; }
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
        get
        {
            string layer = _settings.MaterialName;
            if (layer.Length == 0)
            {
                layer = "the chosen layer";
            }

            string held = "Ctrl erases, Shift smooths, ";
            if (_type == CoatToolType.Erase)
            {
                held = "Ctrl erases every layer, Shift smooths, ";
            }
            else if (_type == CoatToolType.Smooth)
            {
                held = "Ctrl smooths every layer, ";
            }

            string verb = Name.ToLowerInvariant();
            string sizes = FindKey(BrushKeys.Smaller) + " and " + FindKey(BrushKeys.Larger) + " size the brush.";
            return "Drag to " + verb + " " + layer + ". " + held + sizes;
        }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string? FindProblem(ToolMode mode)
    {
        return PaintTools.FindProblem(mode);
    }

    public override bool Edits(SceneEntity entity)
    {
        return _type == CoatToolType.Paint && entity.Entry[PaintTools.DecalKind] is null;
    }

    public override void Chosen(ToolMode mode)
    {
        _mode = (PaintMode)mode;
        _settings.Show(_mode);
    }

    public override void Left()
    {
        _mode!.Stroke.End();
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        SceneEntity thing = _mode!.Thing!;
        _mode.Scene.Selection.Select(thing);
        if (_settings.Material.Length == 0 && !_settings.Choose(thing, 1))
        {
            _mode.Refuse("Pick a layer to paint first, or add one on the right.");
            return;
        }

        SurfaceHit hit = _mode.Hit;
        _mode.Stroke.Begin(Name + " " + thing.Name, thing);
        _last = brush.Point;
        Work(in brush, in hit, ClickSeconds);
    }

    public override void Update(in ToolBrush brush)
    {
        if (!_mode!.Stroke.IsOpen)
        {
            return;
        }

        // By the pointer's way and by the surface's, as that may run away from the view and the camera may move too.
        float way = _mode.PointerWay * _mode.GetPixel(brush.Point);
        float run = Vector3.Distance(_last, brush.Point);
        float most = MathF.Max(way, run);
        int stamps = Math.Clamp((int)MathF.Ceiling(most / (brush.Radius * Spacing)), 1, MostStamps);
        float seconds = brush.Seconds / stamps;
        SurfaceHit hit;
        for (int stamp = 1; stamp < stamps; stamp++)
        {
            Ray ray = _mode.GetRay((float)stamp / stamps);
            if (_mode.TryFind(in ray, out hit))
            {
                Work(in brush, in hit, seconds);
            }
        }

        if (brush.IsOnSurface)
        {
            hit = _mode.Hit;
            Work(in brush, in hit, seconds);
            _last = brush.Point;
        }
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        _mode!.Stroke.End();
    }

    public override bool Cancel()
    {
        if (!_mode!.Stroke.IsOpen)
        {
            return false;
        }

        _mode.Stroke.Cancel();
        return true;
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        int number = FindDigit(key);
        return number > 0 && modifiers == ChordModifiers.None && _settings.Choose(_mode!.Scene.Selection.Selected, number);
    }

    private void Work(in ToolBrush brush, in SurfaceHit hit, float seconds)
    {
        CoatStroke stroke = _mode!.Stroke;
        CoatToolType type = _type;
        bool isAll = _type != CoatToolType.Paint && brush.IsInverted;
        if (brush.IsSmoothing)
        {
            type = CoatToolType.Smooth;
        }
        else if (_type == CoatToolType.Paint && brush.IsInverted)
        {
            type = CoatToolType.Erase;
        }

        string material = _settings.Material;
        int layer = isAll ? 0 : stroke.FindLayer(material);
        if (layer == 0 && type == CoatToolType.Paint)
        {
            if (!stroke.AddLayer(material))
            {
                return;
            }

            layer = stroke.FindLayer(material);
        }

        if (layer == 0 && !isAll)
        {
            stroke.Tell(stroke.Thing!.Name + " has no " + _settings.MaterialName + " painted on it.");
            return;
        }

        stroke.Stamp(type, layer, in hit, in brush, seconds);
    }

    private string FindKey(string binding)
    {
        KeyBinding? bound = _bindings.Get(binding);
        return bound is null || bound.Gesture is null ? "the Brush card" : bound.Gesture;
    }
}

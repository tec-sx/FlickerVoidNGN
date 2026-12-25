using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Graphics.Materials;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using StraylightGame = Straylight.Framework.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// Lays decals by hand: the one in hand lies under the pointer as it would be laid, turned to the surface, and a click makes it an
/// entity of the scene that hangs on what it lies on.
/// </summary>
public sealed class DecalTool : ModeTool
{
    private const double SizeStep = 1.1;
    private const double FineSizeStep = 1.02;
    private const double TurnStep = 5;
    private const double FineTurnStep = 1;

    // Pixels the pointer goes from one laid until the next is in hand, so a second click lays none over it.
    private const float NextPixels = 3;

    private static readonly Vector4 FrameColor = EditorIcons.SelectedColor;

    private readonly DecalToolSettings _settings;
    private readonly KeyBindings _bindings;
    private PaintMode? _mode;
    private DecalGhost? _ghost;

    // Where the pointer has it: the scene's entity it would hang on, null for none.
    private SceneEntity? _holder;
    private Vector3 _point;
    private Vector3 _normal;
    private Vector3 _up;

    // The material in hand as this game has read it, and why it couldn't.
    private StraylightGame? _game;
    private string _path = string.Empty;
    private Material? _material;
    private string? _problem;

    // The one laid last is looked at alone until the pointer goes on from there or something is changed.
    private bool _isResting;
    private Vector3 _laidAt;
    private int _version;

    public DecalTool(DecalToolSettings settings, KeyBindings bindings)
    {
        _settings = settings;
        _bindings = bindings;
    }

    public DecalToolSettings Settings
    {
        get { return _settings; }
    }

    public override string Id
    {
        get { return "Decal"; }
    }

    public override string Name
    {
        get { return "Decal"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Stamp); }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.D); }
    }

    public override string Hint
    {
        get
        {
            string decal = _settings.MaterialName;
            if (decal.Length == 0)
            {
                decal = "the chosen decal";
            }

            return "Click to lay " + decal + ". Ctrl+wheel sizes it, Alt+wheel turns it, with Shift in small steps.";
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
        return entity.Entry[PaintTools.DecalKind] is not null;
    }

    public override void Chosen(ToolMode mode)
    {
        _mode = (PaintMode)mode;
        if (_ghost is null)
        {
            _ghost = new DecalGhost(mode.Scene);
        }

        _settings.Show(_mode);
        SceneEntity? selected = mode.Scene.Selection.Selected;
        if (selected is not null && Edits(selected))
        {
            _settings.TakeOver(selected);
        }
    }

    public override void Left()
    {
        _ghost!.Hide();
        _holder = null;
        _isResting = false;
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        if (!brush.IsOnSurface)
        {
            return;
        }

        if (_settings.Material.Length == 0)
        {
            _mode!.Refuse("Pick what to lay first, on the right.");
            return;
        }

        Follow(in brush);
        if (_ghost!.IsShown)
        {
            Lay();
        }
        else if (_material is null)
        {
            _mode!.Refuse(_problem!);
        }
        else if (_holder is null)
        {
            _mode!.Refuse(TellHolder());
        }
    }

    public override void Update(in ToolBrush brush)
    {
        _settings.Follow();
        Follow(in brush);
    }

    public override bool Scroll(float notches, ChordModifiers modifiers)
    {
        bool isFine = (modifiers & ChordModifiers.Shift) != 0;
        if ((modifiers & ChordModifiers.Ctrl) != 0)
        {
            double step = isFine ? FineSizeStep : SizeStep;
            _settings.Width *= Math.Pow(step, notches);
            return true;
        }

        if ((modifiers & ChordModifiers.Alt) != 0)
        {
            double step = isFine ? FineTurnStep : TurnStep;
            _settings.Turn += step * notches;
            return true;
        }

        return false;
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        if (_bindings.Is(BrushKeys.Smaller, key, modifiers))
        {
            _settings.Width /= SizeStep;
            return true;
        }

        if (_bindings.Is(BrushKeys.Larger, key, modifiers))
        {
            _settings.Width *= SizeStep;
            return true;
        }

        return false;
    }

    /// <summary>Frames the picture, with a line as far out of its middle as it shines from.</summary>
    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        if (!_ghost!.IsShown || _material is null)
        {
            return;
        }

        DecalDescription decal = _settings.Describe(_material);
        Quaternion rotation = DecalPose.Turn(_normal, _up, (float)_settings.Turn);
        Vector3 across = Vector3.Transform(Vector3.UnitX, rotation) * (decal.Size.X / 2);
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation) * (decal.Size.Y / 2);
        ReadOnlySpan<Vector3> corners = stackalloc Vector3[]
        {
            _point - across - up,
            _point + across - up,
            _point + across + up,
            _point - across + up,
        };
        overlay.AddLoop(corners, FrameColor, OverlayLines.Bold);
        overlay.AddLine(_point, _point + (_normal * (decal.Size.Z / 2)), FrameColor, OverlayLines.Bold);
        overlay.AddDot(_point, 2.5f, FrameColor);
    }

    private void Follow(in ToolBrush brush)
    {
        EditorScene scene = _mode!.Scene;
        LoadMaterial(scene.Game);
        _holder = null;
        if (brush.IsOnSurface)
        {
            Entity look = _mode.Hit.Entity;
            Entity carrier = scene.Game.Transforms.GetCarrier(look);
            Matrix4x4 thing = scene.Game.Transforms.GetWorld(look);
            _holder = scene.FindPlacedAbove(look, carrier);
            _point = brush.Point;
            _normal = brush.Normal;
            _up = DecalPose.FindUp(_normal, in thing, _mode.Camera.Right);
        }

        if (_isResting && (_version != _settings.Version || _mode.MeasurePixels(_laidAt, _laidAt, out _) > NextPixels))
        {
            _isResting = false;
        }

        if (_isResting || _holder is null || _material is null)
        {
            _ghost!.Hide();
            return;
        }

        DecalDescription decal = _settings.Describe(_material);
        Quaternion rotation = DecalPose.Turn(_normal, _up, (float)_settings.Turn);
        Entity under = _mode.Coats.FindEntity(_holder);
        _ghost!.Show(in decal, _point, rotation, under);
    }

    private void LoadMaterial(StraylightGame game)
    {
        if (_game == game && string.Equals(_path, _settings.Material, StringComparison.Ordinal))
        {
            return;
        }

        _game = game;
        _path = _settings.Material;
        _material = null;
        if (_path.Length > 0)
        {
            game.Engine.Resources.TryLoad(_path, out _material, out _problem);
        }
    }

    private void Lay()
    {
        EditorScene scene = _mode!.Scene;
        JsonObject entry = new JsonObject();
        entry[SceneEntity.NameKey] = scene.MakeName(_settings.MaterialName);
        entry[SceneEntity.ParentKey] = _holder!.Id;
        Transform place = Tidy(_ghost!.Place);
        SceneTransforms.Write(entry, in place);
        _settings.Write(entry, _material!);
        _ghost.Hide();
        SceneEntity laid = scene.AddEntity(entry, true);
        scene.Selection.Select(laid);
        _settings.TurnAnew();
        _isResting = true;
        _laidAt = _point;
        _version = _settings.Version;
    }

    // A tenth of a millimetre and less is nothing a hand meant, and would fill the file with digits.
    private static Transform Tidy(Transform place)
    {
        place.Position = Round(place.Position, 4);
        place.Scale = Round(place.Scale, 5);
        Quaternion turn = place.Rotation;
        Vector3 axis = Round(new Vector3(turn.X, turn.Y, turn.Z), 6);
        place.Rotation = new Quaternion(axis, MathF.Round(turn.W, 6));
        return place;
    }

    // Adding 0 takes the sign off a zero.
    private static Vector3 Round(Vector3 value, int digits)
    {
        return new Vector3(MathF.Round(value.X, digits), MathF.Round(value.Y, digits), MathF.Round(value.Z, digits)) + Vector3.Zero;
    }

    private string TellHolder()
    {
        SceneEntity? owner = _mode!.Scene.FindPlacedAbove(_mode.Hit.Entity, Entity.None);
        if (owner is null)
        {
            return "The game made this itself: a decal hangs on what is in the scene.";
        }

        return owner.Name + " has a part here that moves by itself and is not in the scene, so nothing can hang on it.";
    }
}

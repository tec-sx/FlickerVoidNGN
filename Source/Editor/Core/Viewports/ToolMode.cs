using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// A mode of the viewport with a tool in hand: it finds the surface under the pointer, keeps the brush and draws its ring over the
/// surface, and gives the tool each press, drag and key. With no tool in hand a click selects as in Composition. What a press does
/// until its release is one undo step of the scene.
/// </summary>
public abstract class ToolMode : IViewportMode
{
    private const float SizeStep = 1.1f;
    private const float ShareStep = 0.05f;
    private const float MostSeconds = 0.1f;

    // Pixels a drag of the brush's size or strength takes to double it, or to go from none to all.
    private const float PixelsToDouble = 120;
    private const float PixelsToFull = 240;

    // Pixels the pointer may stray from a press before it is a drag.
    private const float PressPixels = 3;

    private static readonly Vector4 RingColor = EditorIcons.SelectedColor;
    private static readonly Vector4 InnerColor = new Vector4(1, 0.72f, 0.35f, 0.55f);

    private readonly SceneMode _selecting;
    private ToolBrush _brush;
    private Vector2 _pointer;
    private Vector2 _pointerBefore;
    private int _width;
    private int _height;
    private bool _isInside;
    private bool _isPressed;
    private ChordModifiers _held;
    private BrushDragType _dragging;
    private Vector2 _dragFrom;
    private Vector2 _pressedAt;
    private float _dragStart;

    protected ToolMode(EditorScene scene, EditorCamera camera, SceneMode selecting, ModeTools tools, in ToolBrush brush, float leastRadius, float mostRadius)
    {
        Scene = scene;
        Camera = camera;
        Tools = tools;
        LeastRadius = leastRadius;
        MostRadius = mostRadius;
        _selecting = selecting;
        _brush = brush;
    }

    /// <summary>What the brush's size or strength follows the mouse for, by the key F.</summary>
    private enum BrushDragType
    {
        None,
        Radius,
        Strength,
    }

    /// <summary>Raised when another tool or group is chosen, the brush changes or what a tool works on does, for the rail, the strip and the panel.</summary>
    public event Action? Changed;

    public EditorScene Scene { get; }

    public EditorCamera Camera { get; }

    public ModeTools Tools { get; }

    /// <summary>What the brush's size stays between, in metres.</summary>
    public float LeastRadius { get; }

    public float MostRadius { get; }

    public ToolBrush Brush
    {
        get { return _brush; }
    }

    /// <summary>The tool in hand; null selects.</summary>
    public ModeTool? Tool { get; private set; }

    /// <summary>The group whose tools the strip shows.</summary>
    public ModeToolGroup? Group { get; private set; }

    /// <summary>The scene's steps: a tool records its own among them.</summary>
    public UndoHistory History
    {
        get { return Scene.History; }
    }

    /// <summary>What to do without a tool in hand.</summary>
    public abstract string IdleHint { get; }

    /// <summary>The line at the window's foot with a tool in hand.</summary>
    public virtual string Status
    {
        get
        {
            ModeTool? tool = Tool;
            if (tool is null)
            {
                return IdleHint;
            }

            string text = tool.Name;
            if (tool.UsesBrush)
            {
                text = text + "  " + Radius.ToString("0.##") + " m, " + (Strength * 100).ToString("0") + "%";
            }

            return text + ". " + tool.Hint;
        }
    }

    /// <summary>Whether a press is held or the brush is being sized, so the mode can't be left yet.</summary>
    public bool IsBusy
    {
        get { return _isPressed || _dragging != BrushDragType.None; }
    }

    /// <summary>Whether what is selected now is chosen by a click in the view, which takes no tool in hand.</summary>
    public bool IsSelecting { get; private set; }

    /// <summary>Whether the pointer is still where the button went down, so what is under it is clicked and not dragged.</summary>
    public bool IsNearPress { get; private set; }

    public float Radius
    {
        get { return _brush.Radius; }
        set
        {
            _brush.Radius = Math.Clamp(value, LeastRadius, MostRadius);
            Notify();
        }
    }

    public float Strength
    {
        get { return _brush.Strength; }
        set
        {
            _brush.Strength = Math.Clamp(value, 0, 1);
            Notify();
        }
    }

    public float Falloff
    {
        get { return _brush.Falloff; }
        set
        {
            _brush.Falloff = Math.Clamp(value, 0, 1);
            Notify();
        }
    }

    /// <summary>Takes the tool in hand in place of the one there is, or none to select. One that can't be used in this scene is not taken; see <see cref="ModeTool.FindProblem"/>.</summary>
    public void Choose(ModeTool? tool)
    {
        if (tool == Tool || (tool is not null && tool.FindProblem(this) is not null))
        {
            return;
        }

        ModeTool? old = Tool;
        if (old is not null)
        {
            PointerReleased();
            old.Left();
        }

        EndDrag(true);
        Tool = tool;
        if (tool is not null)
        {
            ModeToolGroup? group = Tools.FindGroup(tool);
            if (group is not null)
            {
                group.LastTool = tool;
                Group = group;
            }

            _selecting.PointerLeft();
            tool.Chosen(this);
        }

        Notify();
    }

    /// <summary>Shows the group's tools in the strip, whichever tool is in hand.</summary>
    public void Show(ModeToolGroup? group)
    {
        if (group is not null)
        {
            Group = group;
            Notify();
        }
    }

    /// <summary>Where the pointer is over a level plane at the height; false when it looks along or away from it.</summary>
    public bool TryPickLevel(float height, out Vector3 point)
    {
        point = default;
        if (_width <= 0 || _height <= 0)
        {
            return false;
        }

        Ray ray = Camera.GetRay(_pointer, _width, _height);
        float distance = (height - ray.Origin.Y) / ray.Direction.Y;
        if (!float.IsFinite(distance) || distance <= 0 || distance > EditorCamera.FarPlane)
        {
            return false;
        }

        point = ray.Origin + (ray.Direction * distance);
        return true;
    }

    /// <summary>The height the pointer is at on the upright line through a place; false when the view looks down it.</summary>
    public bool TryPickHeight(Vector3 foot, out float height)
    {
        height = foot.Y;
        if (_width <= 0 || _height <= 0)
        {
            return false;
        }

        Ray ray = Camera.GetRay(_pointer, _width, _height);
        Vector3 way = ray.Direction;
        float across = 1 - (way.Y * way.Y);
        if (across < 0.01f)
        {
            return false;
        }

        // The two lines are nearest to each other where what is between them is across both.
        Vector3 between = foot - ray.Origin;
        float along = Vector3.Dot(between, way);
        height = foot.Y + (((along * way.Y) - between.Y) / across);
        return true;
    }

    /// <summary>The metres a pixel is at a place, for marks that keep their size on the screen.</summary>
    public float GetPixel(Vector3 place)
    {
        return Camera.WorldUnitsPerPixel(place, Math.Max(_height, 1));
    }

    /// <summary>Whether the pointer is nearer to a mark than so many pixels, which become as many as it is.</summary>
    public bool IsNearer(Vector3 mark, ref float pixels)
    {
        float away = MeasurePixels(mark, mark, out _);
        if (away >= pixels)
        {
            return false;
        }

        pixels = away;
        return true;
    }

    /// <summary>How many pixels the pointer went since the frame before.</summary>
    public float PointerWay
    {
        get { return Vector2.Distance(_pointerBefore, _pointer); }
    }

    /// <summary>The ray through the pointer's way since the frame before, so far along it: 0 where it was then, 1 where it is.</summary>
    public Ray GetRay(float share)
    {
        Vector2 pixel = Vector2.Lerp(_pointerBefore, _pointer, share);
        return Camera.GetRay(pixel, _width, _height);
    }

    /// <summary>How many pixels the pointer is from a line in the world as the view shows it, or from a point given twice, and how far along it.</summary>
    public float MeasurePixels(Vector3 from, Vector3 to, out float share)
    {
        share = 0;
        if (_width <= 0 || _height <= 0)
        {
            return float.MaxValue;
        }

        Vector2 start = Camera.Project(from, _width, _height);
        Vector2 end = Camera.Project(to, _width, _height);
        Vector2 way = end - start;
        float squared = way.LengthSquared();
        if (squared > 0)
        {
            share = Math.Clamp(Vector2.Dot(_pointer - start, way) / squared, 0, 1);
        }

        return Vector2.Distance(_pointer, start + (way * share));
    }

    /// <summary>The held Ctrl, Shift and Alt, as each key and mouse event tells them.</summary>
    public void HoldModifiers(ChordModifiers held)
    {
        _held = held;
    }

    /// <summary>The time since the last frame, before its <see cref="Update"/>.</summary>
    public void Advance(float seconds)
    {
        _brush.Seconds = Math.Clamp(seconds, 0, MostSeconds);
    }

    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        if (_dragging != BrushDragType.None)
        {
            EndDrag(true);
            return;
        }

        ModeTool? tool = Tool;
        if (tool is null)
        {
            IsSelecting = true;
            _selecting.PointerPressed(pixel, width, height);
            IsSelecting = false;
            return;
        }

        Point(pixel, width, height);
        _pointerBefore = pixel;
        FindSurface();
        if (tool.UsesBrush && !_brush.IsOnSurface)
        {
            PressedBeside();
            return;
        }

        _isPressed = true;
        IsNearPress = true;
        _pressedAt = pixel;
        _brush.IsDown = true;
        History.BeginGroup(tool.Name);
        tool.PointerPressed(in _brush);
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        Point(pixel, width, height);
        if (Vector2.Distance(pixel, _pressedAt) > PressPixels)
        {
            IsNearPress = false;
        }

        if (_dragging != BrushDragType.None)
        {
            FollowDrag();
        }
        else if (Tool is null)
        {
            _selecting.PointerMoved(pixel, width, height);
        }
    }

    public void PointerLeft()
    {
        _isInside = false;
        _selecting.PointerLeft();
    }

    public void PointerReleased()
    {
        if (_isPressed)
        {
            _isPressed = false;
            _brush.IsDown = false;
            Tool!.PointerReleased(in _brush);
            History.EndGroup();
            return;
        }

        if (Tool is null)
        {
            IsSelecting = true;
            _selecting.PointerReleased();
            IsSelecting = false;
        }
    }

    /// <summary>Another editor opens over the mode or the game is played: a press ends, and what the tool shows under the pointer goes until that is back.</summary>
    public void Cover()
    {
        PointerReleased();
        PointerLeft();
        Update();
    }

    /// <summary>Finds what is under the pointer again, as the camera may have moved, and lets the tool work.</summary>
    public void Update()
    {
        ModeTool? tool = Tool;
        if (tool is null)
        {
            _selecting.Update();
            return;
        }

        if (_dragging == BrushDragType.None)
        {
            FindSurface();
        }

        tool.Update(in _brush);
        _pointerBefore = _pointer;
    }

    public bool Save()
    {
        return _selecting.Save();
    }

    /// <summary>
    /// A key: Escape cancels what the tool has open, then puts it down; the tool's own keys come before the brush's and those that
    /// take a tool. False when the mode has no use for it.
    /// </summary>
    public bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        if (key == ViewportKey.Escape)
        {
            return Cancel();
        }

        ModeTool? tool = Tool;
        if (tool is not null && _dragging == BrushDragType.None && tool.PressKey(key, modifiers))
        {
            return true;
        }

        KeyBindings bindings = Scene.Tools.Bindings;
        if (tool is not null && tool.UsesBrush)
        {
            // Ctrl and Shift may be held for the brush while a bracket sizes it.
            if (bindings.Is(BrushKeys.Smaller, key, ChordModifiers.None))
            {
                Radius = _brush.Radius / SizeStep;
                return true;
            }

            if (bindings.Is(BrushKeys.Larger, key, ChordModifiers.None))
            {
                Radius = _brush.Radius * SizeStep;
                return true;
            }

            if (bindings.Is(BrushKeys.DragSize, key, modifiers))
            {
                BeginDrag(BrushDragType.Radius, _brush.Radius);
                return true;
            }

            if (bindings.Is(BrushKeys.DragStrength, key, modifiers))
            {
                BeginDrag(BrushDragType.Strength, _brush.Strength);
                return true;
            }
        }

        ModeTool? chosen = Tools.Find(key, modifiers);
        if (chosen is null)
        {
            return false;
        }

        if (!_isPressed)
        {
            Choose(chosen);
        }

        return true;
    }

    /// <summary>The wheel with Ctrl (size), Shift (strength) or Alt (falloff) held; false leaves it to the camera.</summary>
    public bool Scroll(float notches, ChordModifiers modifiers)
    {
        ModeTool? tool = Tool;
        if (tool is null || notches == 0 || modifiers == ChordModifiers.None)
        {
            return false;
        }

        if (!tool.UsesBrush)
        {
            return tool.Scroll(notches, modifiers);
        }

        if ((modifiers & ChordModifiers.Ctrl) != 0)
        {
            Radius = _brush.Radius * MathF.Pow(SizeStep, notches);
        }
        else if ((modifiers & ChordModifiers.Shift) != 0)
        {
            Strength = _brush.Strength + (notches * ShareStep);
        }
        else
        {
            Falloff = _brush.Falloff + (notches * ShareStep);
        }

        return true;
    }

    /// <summary>One thing back: the brush's drag, what the tool has open with the press held, or the tool itself; false with nothing in hand.</summary>
    public bool Cancel()
    {
        if (_dragging != BrushDragType.None)
        {
            EndDrag(false);
            return true;
        }

        ModeTool? tool = Tool;
        if (tool is null)
        {
            return false;
        }

        bool cancelled = tool.Cancel();
        if (_isPressed)
        {
            _isPressed = false;
            _brush.IsDown = false;
            History.CancelGroup();
            return true;
        }

        if (!cancelled)
        {
            Choose(null);
        }

        return true;
    }

    /// <summary>Draws the brush's ring lying on the surface, its hard part inside it and the surface's normal in its middle, then the tool's own marks.</summary>
    public virtual void Draw(OverlayBuilder overlay)
    {
        ModeTool? tool = Tool;
        if (tool is null)
        {
            return;
        }

        if (tool.UsesBrush && _brush.IsOnSurface && (_isInside || _isPressed))
        {
            DrawRing(overlay, _brush.Radius, RingColor, OverlayLines.Bold);
            float hard = _brush.Radius * (1 - _brush.Falloff);
            if (hard > _brush.Radius * 0.02f && _brush.Falloff > 0.02f)
            {
                DrawRing(overlay, hard, InnerColor, OverlayLines.Thin);
            }

            float up = _brush.Radius * 0.15f * (0.3f + _brush.Strength);
            overlay.AddLine(_brush.Point, _brush.Point + (_brush.Normal * up), RingColor, OverlayLines.Bold);
            overlay.AddDot(_brush.Point, 2.5f, RingColor);
        }

        tool.Draw(overlay, in _brush);
    }

    /// <summary>Tells the panel, the rail and the strip to read the mode again; a tool calls it when its own values changed by hand.</summary>
    public void Notify()
    {
        Changed?.Invoke();
    }

    /// <summary>Finds what the mode's tools work on under a ray.</summary>
    protected abstract bool TryPick(Ray ray, out Vector3 point, out Vector3 normal);

    /// <summary>Draws a ring of so many metres about the brush's middle, lying on what the mode's tools work on.</summary>
    protected abstract void DrawRing(OverlayBuilder overlay, float radius, Vector4 color, float width);

    /// <summary>The brush was pressed where there is nothing it works on, for a mode that can tell why.</summary>
    protected virtual void PressedBeside()
    {
    }

    private void Point(Vector2 pixel, int width, int height)
    {
        _pointer = pixel;
        _width = width;
        _height = height;
        _isInside = true;
    }

    private void FindSurface()
    {
        _brush.IsInverted = (_held & ChordModifiers.Ctrl) != 0;
        _brush.IsSmoothing = (_held & ChordModifiers.Shift) != 0;
        _brush.IsOnSurface = false;
        if (_width <= 0 || _height <= 0 || (!_isInside && !_isPressed))
        {
            return;
        }

        Ray ray = Camera.GetRay(_pointer, _width, _height);
        Vector3 point;
        Vector3 normal;
        if (TryPick(ray, out point, out normal))
        {
            _brush.IsOnSurface = true;
            _brush.Point = point;
            _brush.Normal = normal;
        }
    }

    private void BeginDrag(BrushDragType type, float start)
    {
        if (_isPressed)
        {
            return;
        }

        if (_dragging == type)
        {
            EndDrag(true);
            return;
        }

        _dragging = type;
        _dragStart = start;
        _dragFrom = _pointer;
    }

    private void FollowDrag()
    {
        float moved = _pointer.X - _dragFrom.X;
        if (_dragging == BrushDragType.Radius)
        {
            Radius = _dragStart * MathF.Pow(2, moved / PixelsToDouble);
        }
        else
        {
            Strength = _dragStart + (moved / PixelsToFull);
        }
    }

    private void EndDrag(bool keeps)
    {
        BrushDragType ended = _dragging;
        _dragging = BrushDragType.None;
        if (keeps || ended == BrushDragType.None)
        {
            return;
        }

        if (ended == BrushDragType.Radius)
        {
            Radius = _dragStart;
        }
        else
        {
            Strength = _dragStart;
        }
    }
}

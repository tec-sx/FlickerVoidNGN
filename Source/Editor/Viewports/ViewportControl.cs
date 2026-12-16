using System;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

using Straylight.Engine.Managers.Input;

using MouseButton = Avalonia.Input.MouseButton;
using Straylight.Editor.Shell;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The viewport: draws the game's picture of the open scene from the editor's camera about 60 times a second and passes the
/// mouse to the camera by <see cref="CameraGesture"/>, draws the gizmo over the chosen entity and drags its handles; a left click
/// without Alt picks what is under it. While the game plays, the mouse and the keys are the game's.
/// </summary>
public sealed class ViewportControl : Control
{
    private const float DegreesPerPixel = 0.3f;
    private const double ClickSlop = 4;
    private const double HandleThickness = 2.5;
    private const double ArrowPixels = 7;

    private static readonly IBrush AxisX = new SolidColorBrush(Color.FromRgb(0xE0, 0x66, 0x4A));
    private static readonly IBrush AxisY = new SolidColorBrush(Color.FromRgb(0xA6, 0xC3, 0x3F));
    private static readonly IBrush AxisZ = new SolidColorBrush(Color.FromRgb(0x5B, 0x9B, 0xE0));
    private static readonly IBrush Hovered = new SolidColorBrush(Color.FromRgb(0xF5, 0xA6, 0x39));
    private static readonly IBrush Middle = new SolidColorBrush(Color.FromRgb(0xED, 0xE5, 0xD8));

    private readonly DispatcherTimer _timer;
    private WriteableBitmap? _bitmap;
    private byte[] _pixels = Array.Empty<byte>();
    private bool _drawn;
    private Point _lastPointer;
    private CameraGestureType _gesture;
    private int _version = -1;
    private Point? _leftPressedAt;
    private bool _dragging;
    private GizmoAxisType _hovered;

    public ViewportControl()
    {
        Focusable = true;
        ClipToBounds = true;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, Tick);
    }

    private MainViewModel? Model
    {
        get { return DataContext as MainViewModel; }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new Rect(Bounds.Size);
        context.FillRectangle(Brushes.Black, bounds);
        if (_bitmap is not null && _drawn)
        {
            Rect source = new Rect(0, 0, _bitmap.PixelSize.Width, _bitmap.PixelSize.Height);
            context.DrawImage(_bitmap, source, bounds);
        }

        MainViewModel? model = Model;
        if (model is not null && model.Gizmo.IsPlaced && !model.IsPlaying)
        {
            DrawGizmo(context, model.Gizmo, 1 / GetScaling());
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        MainViewModel? model = Model;
        PointerPoint point = e.GetCurrentPoint(this);
        PointerPointProperties properties = point.Properties;
        _lastPointer = e.GetPosition(this);
        _leftPressedAt = null;
        if (model is not null && model.IsPlaying)
        {
            MouseButton pressed = ToButton(properties.PointerUpdateKind);
            model.Feed(InputEvent.MouseMoved((float)(_lastPointer.X * GetScaling()), (float)(_lastPointer.Y * GetScaling())));
            model.Feed(InputEvent.ButtonDown(ViewportKeys.ToButton(pressed)));
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        _gesture = ChooseGesture(e.KeyModifiers, properties);
        if (properties.IsLeftButtonPressed && _gesture == CameraGestureType.None && model is not null)
        {
            if (model.BeginGizmo(ToPixel(_lastPointer)))
            {
                _dragging = true;
                e.Pointer.Capture(this);
                return;
            }

            _leftPressedAt = _lastPointer;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Point released = e.GetPosition(this);
        MainViewModel? model = Model;
        if (model is not null && model.IsPlaying)
        {
            model.Feed(InputEvent.ButtonUp(ViewportKeys.ToButton(e.InitialPressMouseButton)));
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        if (_dragging)
        {
            _dragging = false;
            e.Pointer.Capture(null);
            if (model is not null)
            {
                model.EndGizmo();
            }
        }
        else if (_leftPressedAt is not null && model is not null && e.InitialPressMouseButton == MouseButton.Left)
        {
            Vector moved = released - _leftPressedAt.Value;
            if (Math.Abs(moved.X) <= ClickSlop && Math.Abs(moved.Y) <= ClickSlop)
            {
                model.PickAt(ToPixel(released));
            }
        }

        _leftPressedAt = null;
        PointerPointProperties properties = e.GetCurrentPoint(this).Properties;
        _gesture = ChooseGesture(e.KeyModifiers, properties);
    }

    private static CameraGestureType ChooseGesture(KeyModifiers modifiers, PointerPointProperties properties)
    {
        bool alt = (modifiers & KeyModifiers.Alt) != 0;
        return CameraGesture.Choose(alt, properties.IsLeftButtonPressed, properties.IsMiddleButtonPressed, properties.IsRightButtonPressed);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point position = e.GetPosition(this);
        Vector moved = position - _lastPointer;
        _lastPointer = position;
        MainViewModel? model = Model;
        if (model is null)
        {
            return;
        }

        if (model.IsPlaying)
        {
            System.Numerics.Vector2 seen = ToPixel(position);
            model.Feed(InputEvent.MouseMoved(seen.X, seen.Y));
            return;
        }

        if (_dragging)
        {
            bool snap = (e.KeyModifiers & KeyModifiers.Control) != 0;
            model.DragGizmo(ToPixel(position), snap);
            return;
        }

        GizmoAxisType hovered = model.Gizmo.HitTest(ToPixel(position));
        if (hovered != _hovered)
        {
            _hovered = hovered;
            InvalidateVisual();
        }

        if (_gesture == CameraGestureType.Orbit)
        {
            model.Camera.Orbit((float)(-moved.X * DegreesPerPixel), (float)(moved.Y * DegreesPerPixel));
        }
        else if (_gesture == CameraGestureType.Pan && Bounds.Height > 0)
        {
            float right = (float)(moved.X / Bounds.Height);
            float up = (float)(-moved.Y / Bounds.Height);
            model.Camera.Pan(right, up);
        }
        else if (_gesture == CameraGestureType.Zoom)
        {
            float notches = CameraGesture.GetZoomNotches((float)moved.X, (float)moved.Y);
            model.Camera.Zoom(notches);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        MainViewModel? model = Model;
        if (model is null)
        {
            return;
        }

        if (model.IsPlaying)
        {
            model.Feed(InputEvent.Scrolled((float)e.Delta.Y));
            return;
        }

        model.Camera.Zoom((float)e.Delta.Y);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        MainViewModel? model = Model;
        if (model is not null && model.IsPlaying)
        {
            model.Feed(InputEvent.KeyDown(ViewportKeys.ToKey(e.PhysicalKey)));
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        MainViewModel? model = Model;
        if (model is not null && model.IsPlaying)
        {
            model.Feed(InputEvent.KeyUp(ViewportKeys.ToKey(e.PhysicalKey)));
            e.Handled = true;
            return;
        }

        base.OnKeyUp(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        MainViewModel? model = Model;
        if (model is not null && model.IsPlaying && e.Text is not null)
        {
            for (int index = 0; index < e.Text.Length; index++)
            {
                model.Feed(InputEvent.TextTyped(e.Text[index]));
            }

            e.Handled = true;
            return;
        }

        base.OnTextInput(e);
    }

    private static MouseButton ToButton(PointerUpdateKind kind)
    {
        if (kind == PointerUpdateKind.MiddleButtonPressed)
        {
            return MouseButton.Middle;
        }

        if (kind == PointerUpdateKind.RightButtonPressed)
        {
            return MouseButton.Right;
        }

        if (kind == PointerUpdateKind.XButton1Pressed)
        {
            return MouseButton.XButton1;
        }

        if (kind == PointerUpdateKind.XButton2Pressed)
        {
            return MouseButton.XButton2;
        }

        return MouseButton.Left;
    }

    // A point of the control as a pixel of the picture, which is drawn at the screen's scaling.
    private System.Numerics.Vector2 ToPixel(Point point)
    {
        double scaling = GetScaling();
        return new System.Numerics.Vector2((float)(point.X * scaling), (float)(point.Y * scaling));
    }

    private void DrawGizmo(DrawingContext context, TransformGizmo gizmo, double toControl)
    {
        Point origin = ToPoint(gizmo.Origin, toControl);
        GizmoAxisType active = gizmo.DragAxis;
        if (active == GizmoAxisType.None)
        {
            active = _hovered;
        }

        for (int axis = 1; axis <= 3; axis++)
        {
            GizmoAxisType type = (GizmoAxisType)axis;
            if (!gizmo.IsShown(type))
            {
                continue;
            }

            IBrush brush = GetBrush(type, active);
            Pen pen = new Pen(brush, HandleThickness);
            if (gizmo.Mode == GizmoModeType.Rotate)
            {
                ReadOnlySpan<System.Numerics.Vector2> ring = gizmo.GetRing(type);
                for (int index = 0; index + 1 < ring.Length; index++)
                {
                    context.DrawLine(pen, ToPoint(ring[index], toControl), ToPoint(ring[index + 1], toControl));
                }

                continue;
            }

            Point end = ToPoint(gizmo.GetEnd(type), toControl);
            context.DrawLine(pen, origin, end);
            if (gizmo.Mode == GizmoModeType.Scale)
            {
                Rect box = new Rect(end.X - ArrowPixels * 0.5, end.Y - ArrowPixels * 0.5, ArrowPixels, ArrowPixels);
                context.FillRectangle(brush, box);
            }
            else
            {
                DrawArrowHead(context, brush, origin, end);
            }
        }

        if (gizmo.Mode == GizmoModeType.Scale)
        {
            IBrush middle = Middle;
            if (active == GizmoAxisType.All)
            {
                middle = Hovered;
            }

            double size = TransformGizmo.MiddlePixels * toControl * 1.2;
            context.FillRectangle(middle, new Rect(origin.X - size * 0.5, origin.Y - size * 0.5, size, size));
        }
    }

    private static void DrawArrowHead(DrawingContext context, IBrush brush, Point from, Point to)
    {
        Vector along = to - from;
        double length = Math.Sqrt((along.X * along.X) + (along.Y * along.Y));
        if (length <= 0)
        {
            return;
        }

        Vector unit = along / length;
        Vector across = new Vector(-unit.Y, unit.X);
        Point tip = to + (unit * ArrowPixels);
        Point left = to + (across * (ArrowPixels * 0.5));
        Point right = to - (across * (ArrowPixels * 0.5));
        StreamGeometry geometry = new StreamGeometry();
        using (StreamGeometryContext figure = geometry.Open())
        {
            figure.BeginFigure(tip, true);
            figure.LineTo(left);
            figure.LineTo(right);
            figure.EndFigure(true);
        }

        context.DrawGeometry(brush, null, geometry);
    }

    private static IBrush GetBrush(GizmoAxisType axis, GizmoAxisType active)
    {
        if (axis == active)
        {
            return Hovered;
        }

        if (axis == GizmoAxisType.X)
        {
            return AxisX;
        }

        if (axis == GizmoAxisType.Y)
        {
            return AxisY;
        }

        return AxisZ;
    }

    private static Point ToPoint(System.Numerics.Vector2 pixel, double toControl)
    {
        return new Point(pixel.X * toControl, pixel.Y * toControl);
    }

    private double GetScaling()
    {
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top is null)
        {
            return 1;
        }

        return top.RenderScaling;
    }

    private void Tick(object? sender, EventArgs e)
    {
        MainViewModel? model = Model;
        if (model is null || !IsEffectivelyVisible)
        {
            return;
        }

        double scaling = GetScaling();
        int width = Math.Max(1, (int)(Bounds.Width * scaling));
        int height = Math.Max(1, (int)(Bounds.Height * scaling));
        if (_bitmap is null || _bitmap.PixelSize.Width != width || _bitmap.PixelSize.Height != height)
        {
            _bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96 * scaling, 96 * scaling), PixelFormat.Rgba8888, AlphaFormat.Opaque);
            _pixels = new byte[width * height * 4];
        }

        if (!model.Render(width, height, _pixels))
        {
            return;
        }

        using (ILockedFramebuffer frame = _bitmap.Lock())
        {
            int rowBytes = width * 4;
            for (int y = 0; y < height; y++)
            {
                IntPtr row = frame.Address + (y * frame.RowBytes);
                Marshal.Copy(_pixels, y * rowBytes, row, rowBytes);
            }
        }

        _drawn = true;
        int version = -1;
        if (model.Document is not null)
        {
            version = model.Document.Version;
        }

        if (version != _version)
        {
            _version = version;
            model.NoteEdit();
        }

        InvalidateVisual();
    }
}

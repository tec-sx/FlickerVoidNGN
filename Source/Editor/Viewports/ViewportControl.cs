using System;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

using Straylight.Editor.Shell;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The viewport: draws the game's picture of the open scene from the editor's camera about 60 times a second and passes the
/// mouse to the camera by <see cref="CameraGesture"/>; a left click without Alt picks what is under it.
/// </summary>
public sealed class ViewportControl : Control
{
    private const float DegreesPerPixel = 0.3f;

    private readonly DispatcherTimer _timer;
    private WriteableBitmap? _bitmap;
    private byte[] _pixels = Array.Empty<byte>();
    private bool _drawn;
    private Point _lastPointer;
    private CameraGestureType _gesture;
    private int _version = -1;
    private Point? _leftPressedAt;
    private const double ClickSlop = 4;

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
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPointProperties properties = e.GetCurrentPoint(this).Properties;
        _gesture = ChooseGesture(e.KeyModifiers, properties);
        _lastPointer = e.GetPosition(this);
        _leftPressedAt = null;
        if (properties.IsLeftButtonPressed && _gesture == CameraGestureType.None)
        {
            _leftPressedAt = _lastPointer;
        }

        Focus();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Point released = e.GetPosition(this);
        MainViewModel? model = Model;
        if (_leftPressedAt is not null && model is not null && e.InitialPressMouseButton == MouseButton.Left)
        {
            Vector moved = released - _leftPressedAt.Value;
            if (Math.Abs(moved.X) <= ClickSlop && Math.Abs(moved.Y) <= ClickSlop)
            {
                double scaling = GetScaling();
                System.Numerics.Vector2 pixel = new System.Numerics.Vector2((float)(released.X * scaling), (float)(released.Y * scaling));
                model.PickAt(pixel);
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
        if (model is not null)
        {
            model.Camera.Zoom((float)e.Delta.Y);
        }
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

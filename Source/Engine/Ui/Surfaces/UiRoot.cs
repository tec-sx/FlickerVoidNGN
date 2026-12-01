using System.Diagnostics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform;
using Avalonia.Platform.Surfaces;
using Avalonia.Rendering.Composition;

namespace FlickerVoid.Engine.Ui.Surfaces;

/// <summary>
/// What the game's interface has in place of a window. Avalonia lays the controls out for its size, routes the mouse, keys and typed
/// text it is handed to them and knows what is under the pointer, but it has no surface to draw on, so Avalonia paints nothing of its
/// own: a window's worth of pixels on every change is what a headless window costs, and the surface paints the parts itself.
/// </summary>
internal sealed class UiRoot : ITopLevelImpl
{
    private static Compositor? _compositor;

    private readonly MouseDevice _mouse = new();
    private readonly IKeyboardDevice _keyboard = AvaloniaLocator.Current.GetRequiredService<IKeyboardDevice>();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private IInputRoot? _inputRoot;

    public UiRoot(Size size)
    {
        ClientSize = size;
        _compositor ??= new Compositor(null);
    }

    public Size ClientSize { get; private set; }

    public double RenderScaling => 1;

    public double DesktopScaling => 1;

    public IPlatformHandle? Handle => null;

    public IPlatformRenderSurface[] Surfaces { get; } = [];

    /// <summary>One for every root, as each one made joins Avalonia's render timer for good.</summary>
    public Compositor Compositor => _compositor!;

    public WindowTransparencyLevel TransparencyLevel => WindowTransparencyLevel.Transparent;

    public AcrylicPlatformCompensationLevels AcrylicCompensationLevels { get; } = new(1, 1, 1);

    public Action<RawInputEventArgs>? Input { get; set; }

    public Action<Rect>? Paint { get; set; }

    public Action<Size, WindowResizeReason>? Resized { get; set; }

    public Action<double>? ScalingChanged { get; set; }

    public Action<WindowTransparencyLevel>? TransparencyLevelChanged { get; set; }

    public Action? Closed { get; set; }

    public Action? LostFocus { get; set; }

    public void Resize(Size size)
    {
        ClientSize = size;
        Resized?.Invoke(size, WindowResizeReason.Application);
    }

    public void MovePointer(Point point) => SendPointer(RawPointerEventType.Move, point);

    public void PressButton(Point point, MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Left:
                SendPointer(RawPointerEventType.LeftButtonDown, point);
                break;
            case MouseButton.Right:
                SendPointer(RawPointerEventType.RightButtonDown, point);
                break;
            case MouseButton.Middle:
                SendPointer(RawPointerEventType.MiddleButtonDown, point);
                break;
        }
    }

    public void ReleaseButton(Point point, MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Left:
                SendPointer(RawPointerEventType.LeftButtonUp, point);
                break;
            case MouseButton.Right:
                SendPointer(RawPointerEventType.RightButtonUp, point);
                break;
            case MouseButton.Middle:
                SendPointer(RawPointerEventType.MiddleButtonUp, point);
                break;
        }
    }

    public void Scroll(Point point, Vector delta)
    {
        if (_inputRoot is null)
        {
            return;
        }

        RawMouseWheelEventArgs wheel = new(_mouse, Timestamp, _inputRoot, point, delta, RawInputModifiers.None);
        Input?.Invoke(wheel);
    }

    public void PressKey(Key key) => SendKey(RawKeyEventType.KeyDown, key);

    public void ReleaseKey(Key key) => SendKey(RawKeyEventType.KeyUp, key);

    public void Type(string text)
    {
        if (_inputRoot is null)
        {
            return;
        }

        RawTextInputEventArgs typed = new(_keyboard, Timestamp, _inputRoot, text);
        Input?.Invoke(typed);
    }

    public void SetInputRoot(IInputRoot inputRoot) => _inputRoot = inputRoot;

    public Point PointToClient(PixelPoint point) => point.ToPoint(1);

    public PixelPoint PointToScreen(Point point) => PixelPoint.FromPoint(point, 1);

    public IPopupImpl? CreatePopup() => null;

    public object? TryGetFeature(Type featureType) => null;

    public void SetCursor(ICursorImpl? cursor)
    {
    }

    public void SetTransparencyLevelHint(IReadOnlyList<WindowTransparencyLevel> transparencyLevels)
    {
    }

    public void SetFrameThemeVariant(PlatformThemeVariant? themeVariant)
    {
    }

    public void Dispose() => _mouse.Dispose();

    /// <summary>Milliseconds, which Avalonia tells a double click by.</summary>
    private ulong Timestamp => (ulong)_clock.ElapsedMilliseconds;

    private void SendPointer(RawPointerEventType type, Point point)
    {
        if (_inputRoot is null)
        {
            return;
        }

        RawPointerEventArgs pointer = new(_mouse, Timestamp, _inputRoot, type, point, RawInputModifiers.None);
        Input?.Invoke(pointer);
    }

    private void SendKey(RawKeyEventType type, Key key)
    {
        if (_inputRoot is null)
        {
            return;
        }

        RawKeyEventArgs pressed = new(_keyboard, Timestamp, _inputRoot, type, key, RawInputModifiers.None, PhysicalKey.None, null);
        Input?.Invoke(pressed);
    }
}

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using InputEvent = Straylight.Engine.Managers.Input.InputEvent;

using AvaloniaPixelFormat = Avalonia.Platform.PixelFormat;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The view of a <see cref="ViewportViewModel"/>: shows the game's frames, copied from the GPU each frame, and passes the mouse and
/// keys over it to the view model's camera; while the game plays they go to the game. A frame is drawn each time Avalonia draws one.
/// </summary>
public sealed partial class ViewportControl : Control, ICustomHitTest
{
    /// <summary>Avalonia reports a wheel notch as a delta of one.</summary>
    private const float NotchesPerDelta = 1;

    /// <summary>How far the mouse may move, in pixels, for a right-click to open the options menu rather than look round.</summary>
    private const double ClickSlop = 4;

    private readonly Stopwatch _clock = new();
    private readonly HashSet<ViewportKey> _keys = [];
    private WriteableBitmap? _bitmap;
    private bool _drawn;
    private bool _running;
    private bool _updateQueued;
    private ViewportButtons _buttons;
    private bool _alt;
    private Point? _lastPointer;
    private Point? _rightPressedAt;
    private Vector2 _mouseDelta;
    private float _wheel;

    public ViewportControl()
    {
        Focusable = true;
        ClipToBounds = true;
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        AddHandler(DragDrop.DropEvent, HandleDrop);
    }

    private ViewportViewModel? ViewModel => DataContext as ViewportViewModel;

    public bool HitTest(Point point)
    {
        Rect bounds = new(Bounds.Size);
        return bounds.Contains(point);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Initialize();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _running = false;
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        context.FillRectangle(Brushes.Black, bounds);
        if (_bitmap is not null && _drawn)
        {
            Rect source = new(0, 0, _bitmap.PixelSize.Width, _bitmap.PixelSize.Height);
            context.DrawImage(_bitmap, source, bounds);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            QueueNextFrame();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        e.Pointer.Capture(this);
        if (ViewModel is { IsPlaying: true } playing)
        {
            PointerPoint pressedPoint = e.GetCurrentPoint(this);
            Vector2 at = ToPixels(pressedPoint.Position);
            playing.Feed(InputEvent.MouseMoved(at.X, at.Y));
            MouseButton button = ToButton(pressedPoint.Properties.PointerUpdateKind);
            playing.Feed(InputEvent.ButtonDown(GameKeys.ToButton(button)));
            e.Handled = true;
            return;
        }

        TrackPointer(e);
        PointerPoint point = e.GetCurrentPoint(this);
        bool leftClick = point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed;
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            _rightPressedAt = point.Position;
        }

        if (leftClick && !_alt)
        {
            ViewportViewModel? viewModel = ViewModel;
            PixelSize size = GetPixelSize();
            Vector2 pixel = ToPixels(point.Position);
            if (e.ClickCount == 2)
            {
                viewModel?.DoubleClicked(pixel, size.Width, size.Height, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            }
            else
            {
                viewModel?.PointerPressed(pixel, size.Width, size.Height, e.KeyModifiers.HasFlag(KeyModifiers.Shift), e.KeyModifiers.HasFlag(KeyModifiers.Control));
            }
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (ViewModel is { IsPlaying: true } playing)
        {
            playing.Feed(InputEvent.ButtonUp(GameKeys.ToButton(e.InitialPressMouseButton)));
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        TrackPointer(e);
        if (e.InitialPressMouseButton == MouseButton.Left)
        {
            ViewModel?.PointerReleased();
        }

        if (_buttons == ViewportButtons.None)
        {
            e.Pointer.Capture(null);
        }

        Point released = e.GetPosition(this);
        if (e.InitialPressMouseButton == MouseButton.Right && _rightPressedAt is { } pressed && !_alt)
        {
            Point moved = released - pressed;
            if (Math.Abs(moved.X) <= ClickSlop && Math.Abs(moved.Y) <= ClickSlop)
            {
                ShowOptions(released);
            }
        }

        if (e.InitialPressMouseButton == MouseButton.Right)
        {
            _rightPressedAt = null;
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (ViewModel is { IsPlaying: true } playing)
        {
            Vector2 at = ToPixels(e.GetPosition(this));
            playing.Feed(InputEvent.MouseMoved(at.X, at.Y));
            return;
        }

        TrackPointer(e);
        PointerPoint point = e.GetCurrentPoint(this);
        PixelSize size = GetPixelSize();
        Vector2 pixel = ToPixels(point.Position);
        ViewModel?.PointerMoved(pixel, size.Width, size.Height);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        ViewModel?.PointerLeft();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _buttons = ViewportButtons.None;
        _lastPointer = null;
        ViewModel?.PointerReleased();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (ViewModel is { IsPlaying: true } playing)
        {
            playing.Feed(InputEvent.Scrolled((float)e.Delta.Y));
            e.Handled = true;
            return;
        }

        _wheel += (float)e.Delta.Y * NotchesPerDelta;
        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (ViewModel is { IsPlaying: true } playing && !IsStopKey(e))
        {
            playing.Feed(InputEvent.KeyDown(GameKeys.ToKey(e.PhysicalKey)));
            e.Handled = true;
            return;
        }

        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        if (ViewportKeys.From(e.Key) is { } key)
        {
            _keys.Add(key);
            ViewModel?.KeyPressed(key, _buttons, e.KeyModifiers.HasFlag(KeyModifiers.Control));
        }

        // Alt alone would otherwise move focus to the window's access keys; Ctrl shortcuts (undo, save) go on to the window.
        e.Handled = !e.KeyModifiers.HasFlag(KeyModifiers.Control);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (ViewModel is { IsPlaying: true } playing)
        {
            playing.Feed(InputEvent.KeyUp(GameKeys.ToKey(e.PhysicalKey)));
            e.Handled = true;
            return;
        }

        if (ViewportKeys.From(e.Key) is { } key)
        {
            _keys.Remove(key);
        }

        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        e.Handled = true;
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        _keys.Clear();
        _alt = false;
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (ViewModel is { IsPlaying: true } playing && e.Text is { } text)
        {
            for (int index = 0; index < text.Length; index++)
            {
                playing.Feed(InputEvent.TextTyped(text[index]));
            }

            e.Handled = true;
        }
    }

    /// <summary>Shift+Escape stops a game played in the viewport; every other key goes to the game.</summary>
    private static bool IsStopKey(KeyEventArgs e)
    {
        return e.Key == Key.Escape && e.KeyModifiers.HasFlag(KeyModifiers.Shift);
    }

    private static MouseButton ToButton(PointerUpdateKind kind)
    {
        switch (kind)
        {
            case PointerUpdateKind.MiddleButtonPressed:
                return MouseButton.Middle;
            case PointerUpdateKind.RightButtonPressed:
                return MouseButton.Right;
            case PointerUpdateKind.XButton1Pressed:
                return MouseButton.XButton1;
            case PointerUpdateKind.XButton2Pressed:
                return MouseButton.XButton2;
            default:
                return MouseButton.Left;
        }
    }

    private double GetScaling() => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;

    /// <summary>A right-click that didn't look round: selects what is under the mouse and offers what to do with it.</summary>
    private void ShowOptions(Point position)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        PixelSize size = GetPixelSize();
        Vector2 pixel = ToPixels(position);
        _keys.Clear();
        viewModel.SelectAt(pixel, size.Width, size.Height);
        MenuChoice add = EditorMenus.AddEntry(this);
        MenuChoice duplicate = new("Duplicate", viewModel.DuplicateSelected, "Entity", "Duplicate", "Ctrl+D");
        MenuChoice delete = new("Delete", viewModel.DeleteSelected, "Entity", "Delete", "Delete");
        MenuChoice frame = new("Frame Selected", viewModel.FrameSelected, "View", "Search", "F");
        List<MenuChoice> choices = [add, frame];
        if (viewModel.Selection.Selected is not null)
        {
            choices.Add(duplicate);
            choices.Add(delete);
        }

        AddUndoChoices(choices, viewModel.Scene.History);
        EditorMenus.ShowOptions(this, choices, MenuGrouping.Separators);
    }

    private static void AddUndoChoices(List<MenuChoice> choices, UndoHistory history)
    {
        if (history.UndoName is { } undoName)
        {
            choices.Add(new MenuChoice($"Undo {undoName}", () => history.Undo(), "Edit", "Undo", "Ctrl+Z"));
        }

        if (history.RedoName is { } redoName)
        {
            choices.Add(new MenuChoice($"Redo {redoName}", () => history.Redo(), "Edit", "Redo", "Ctrl+Y"));
        }
    }

    private void HandleDragOver(object? sender, DragEventArgs e)
    {
        bool placeable = AssetDrag.GetPlaceable(e.DataTransfer) is not null;
        e.DragEffects = placeable ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void HandleDrop(object? sender, DragEventArgs e)
    {
        string? asset = AssetDrag.GetPlaceable(e.DataTransfer);
        if (asset is null || ViewModel is not { } viewModel)
        {
            return;
        }

        Point position = e.GetPosition(this);
        PixelSize size = GetPixelSize();
        Vector2 pixel = ToPixels(position);
        viewModel.DropAsset(asset, pixel, size.Width, size.Height);
        Focus();
        e.Handled = true;
    }

    private PixelSize GetPixelSize()
    {
        double scaling = GetScaling();
        return PixelSize.FromSize(Bounds.Size, scaling);
    }

    private Vector2 ToPixels(Point position)
    {
        float scaling = (float)GetScaling();
        return new Vector2((float)position.X, (float)position.Y) * scaling;
    }

    private void TrackPointer(PointerEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(this);
        PointerPointProperties properties = point.Properties;
        ViewportButtons buttons = ViewportButtons.None;
        if (properties.IsLeftButtonPressed)
        {
            buttons |= ViewportButtons.Left;
        }

        if (properties.IsMiddleButtonPressed)
        {
            buttons |= ViewportButtons.Middle;
        }

        if (properties.IsRightButtonPressed)
        {
            buttons |= ViewportButtons.Right;
        }

        _buttons = buttons;
        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        if (_lastPointer is { } last)
        {
            Point moved = point.Position - last;
            _mouseDelta += new Vector2((float)moved.X, (float)moved.Y);
        }

        _lastPointer = point.Position;
    }

    private void Initialize()
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null)
        {
            return;
        }

        _running = true;
        _clock.Restart();
        QueueNextFrame();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree() && !_running)
        {
            Initialize();
        }
    }

    /// <summary>How often a hidden viewport looks whether it is shown again.</summary>
    public static readonly TimeSpan HiddenInterval = TimeSpan.FromMilliseconds(200);

    private void QueueNextFrame()
    {
        if (!_running || _updateQueued)
        {
            return;
        }

        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top is null)
        {
            return;
        }

        _updateQueued = true;
        top.RequestAnimationFrame(UpdateFrame);
    }

    private void UpdateFrame(TimeSpan time)
    {
        _updateQueued = false;
        if (!_running)
        {
            return;
        }

        // Hidden behind another editor: nothing is drawn, and the loop only looks again now and then.
        if (!IsEffectivelyVisible || ViewModel is not { } viewModel)
        {
            _clock.Restart();
            DispatcherTimer.RunOnce(QueueNextFrame, HiddenInterval, DispatcherPriority.Background);
            return;
        }

        PixelSize size = GetPixelSize();
        if (size.Width > 0 && size.Height > 0)
        {
            float seconds = (float)_clock.Elapsed.TotalSeconds;
            _clock.Restart();
            try
            {
                MoveCamera(seconds, size.Height);
                Draw(viewModel, size);
            }
            catch (Exception exception) when (exception is InvalidOperationException or IOException or Straylight.Engine.Services.Resources.ResourceException)
            {
                viewModel.Status = exception.Message;
            }
        }

        QueueNextFrame();
    }

    /// <summary>Hands the input gathered since the last frame to the view model, with the mouse in pixels.</summary>
    private void MoveCamera(float seconds, int viewportHeight)
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null || viewModel.IsPlaying)
        {
            _mouseDelta = Vector2.Zero;
            _wheel = 0;
            return;
        }

        double scaling = GetScaling();
        Vector2 pixels = _mouseDelta * (float)scaling;
        ViewportInput input = new(_buttons, _alt, _keys, pixels, _wheel);
        viewModel.Update(input, seconds, viewportHeight);
        _mouseDelta = Vector2.Zero;
        _wheel = 0;
    }

    /// <summary>Runs the game's frame at the viewport's size and copies its picture into the bitmap shown.</summary>
    private void Draw(ViewportViewModel viewModel, PixelSize size)
    {
        EditorView view = viewModel.Scene.View;
        view.Resize(size.Width, size.Height);
        viewModel.Scene.ShowChanges();
        view.Grid.Visible = viewModel.IsGridVisible;
        view.Grid.CellSize = viewModel.GridSize;
        view.Grid.MajorCellSize = viewModel.GridSize * 10;
        double frameScaling = GetScaling();
        viewModel.UpdateCharacter(size.Width, size.Height, frameScaling);
        viewModel.BuildOverlay(view.Overlay, size.Height);
        int width = view.Width;
        int height = view.Height;
        if (_bitmap is null || _bitmap.PixelSize.Width != width || _bitmap.PixelSize.Height != height)
        {
            double scaling = GetScaling();
            _bitmap = new WriteableBitmap(new PixelSize(width, height), new Avalonia.Vector(96 * scaling, 96 * scaling), AvaloniaPixelFormat.Rgba8888, AlphaFormat.Opaque);
        }

        // The picture is read back straight into the bitmap's memory, with no copy between.
        bool rendered;
        using (ILockedFramebuffer frame = _bitmap.Lock())
        {
            int length = frame.RowBytes * height;
            Span<byte> pixels;
            unsafe
            {
                pixels = new Span<byte>((void*)frame.Address, length);
            }

            rendered = view.Render(viewModel.Camera, pixels, frame.RowBytes);
        }

        if (!rendered)
        {
            viewModel.StopPlaying();
            return;
        }

        _drawn = true;
        viewModel.FrameDrawn();
        InvalidateVisual();
    }
}

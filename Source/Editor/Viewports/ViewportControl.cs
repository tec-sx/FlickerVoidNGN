using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering;
using Avalonia.Rendering.Composition;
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
using Straylight.Engine.Graphics.Textures;
using ChordModifiers = Straylight.Editor.Core.Input.ChordModifiers;
using ViewportBindings = Straylight.Editor.Core.Input.ViewportBindings;
using InputEvent = Straylight.Engine.Input.InputEvent;

using AvaloniaPixelFormat = Avalonia.Platform.PixelFormat;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The view of a <see cref="ViewportViewModel"/>: shows the game's frames and passes the mouse and keys over it to the view model's
/// camera; while the game plays they go to the game. Where Avalonia runs on Vulkan and the device can share, it imports the view's
/// shared texture and semaphores once per size and draws a frame once Avalonia has taken the one before; elsewhere each frame is read
/// back into a bitmap.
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
    private Cursor? _toolCursor;
    private bool _showsToolCursor;
    private CompositionSurfaceVisual? _visual;
    private CompositionDrawingSurface? _surface;
    private ICompositionGpuInterop? _interop;
    private ICompositionImportedGpuImage? _image;
    private ICompositionImportedGpuSemaphore? _ready;
    private ICompositionImportedGpuSemaphore? _released;
    private Task _lastUpdate = Task.CompletedTask;
    private TopLevel? _top;
    private bool _sharing;
    private bool _drawn;
    private bool _running;
    private bool _updateQueued;
    private ViewportButtons _buttons;
    private bool _alt;
    private Point? _lastPointer;
    private Point? _rightPressedAt;

    /// <summary>Where the left button went down with Alt held: a release there is a click (a loop pick), a drag an orbit.</summary>
    private Point? _altPressedAt;

    /// <summary>The buttons whose press kept or cancelled G, R or S: until they are let go they neither look round nor open the menu.</summary>
    private ViewportButtons _swallowed;

    private MeshToolsViewModel? _menus;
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
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top is not null)
        {
            top.AddHandler(KeyDownEvent, HandleCapturedKeyDown, RoutingStrategies.Tunnel);
            top.AddHandler(KeyUpEvent, HandleCapturedKeyUp, RoutingStrategies.Tunnel);
            top.AddHandler(TextInputEvent, HandleCapturedTextInput, RoutingStrategies.Tunnel);
            _top = top;
        }

        Initialize();
    }

    protected override async void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_top is not null)
        {
            _top.RemoveHandler(KeyDownEvent, HandleCapturedKeyDown);
            _top.RemoveHandler(KeyUpEvent, HandleCapturedKeyUp);
            _top.RemoveHandler(TextInputEvent, HandleCapturedTextInput);
            _top = null;
        }

        _running = false;
        await _lastUpdate;
        await DisposeImportsAsync();
        if (_surface is not null)
        {
            _surface.Dispose();
            _surface = null;
        }

        _sharing = false;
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
        if (ViewModel is { IsPlaying: true, IsCaptured: false } released)
        {
            released.Capture();
            e.Handled = true;
            return;
        }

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

        if (EndTransform(e))
        {
            return;
        }

        TrackPointer(e);
        PointerPoint point = e.GetCurrentPoint(this);
        bool leftClick = point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed;
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            _rightPressedAt = point.Position;
        }

        if (leftClick && _alt)
        {
            _altPressedAt = point.Position;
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
            if (playing.IsCaptured)
            {
                playing.Feed(InputEvent.ButtonUp(GameKeys.ToButton(e.InitialPressMouseButton)));
            }

            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        ViewportButtons button = ToViewportButton(e.InitialPressMouseButton);
        if ((_swallowed & button) != 0)
        {
            _swallowed &= ~button;
            TrackPointer(e);
            if (_buttons == ViewportButtons.None)
            {
                e.Pointer.Capture(null);
            }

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

        if (e.InitialPressMouseButton == MouseButton.Left && _altPressedAt is { } altPressed)
        {
            _altPressedAt = null;
            Point altMoved = released - altPressed;
            if (Math.Abs(altMoved.X) <= ClickSlop && Math.Abs(altMoved.Y) <= ClickSlop)
            {
                PixelSize size = GetPixelSize();
                Vector2 pixel = ToPixels(released);
                bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
                bool ring = e.KeyModifiers.HasFlag(KeyModifiers.Control);
                ViewModel?.AltClicked(pixel, size.Width, size.Height, shift, ring);
            }
        }

        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (ViewModel is { IsPlaying: true } playing)
        {
            if (playing.IsCaptured)
            {
                Vector2 at = ToPixels(e.GetPosition(this));
                playing.Feed(InputEvent.MouseMoved(at.X, at.Y));
            }

            return;
        }

        TrackPointer(e);
        PointerPoint point = e.GetCurrentPoint(this);
        PixelSize size = GetPixelSize();
        Vector2 pixel = ToPixels(point.Position);
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is not null)
        {
            TakeKeys(viewModel);
            ChordModifiers held = ViewportKeys.GetModifiers(e.KeyModifiers);
            viewModel.HoldModifiers(held);
            viewModel.PointerMoved(pixel, size.Width, size.Height);
        }
    }

    // A tool in hand has keys of its own, and a press that brought them here would use it already. What is being typed goes on.
    private void TakeKeys(ViewportViewModel viewModel)
    {
        ToolMode? mode = viewModel.ToolMode;
        TopLevel? window = TopLevel.GetTopLevel(this);
        if (IsFocused || mode is null || mode.Tool is null || window is null || window.FocusManager is null)
        {
            return;
        }

        IInputElement? focused = window.FocusManager.GetFocusedElement();
        if (focused is not TextBox)
        {
            Focus();
        }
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
            if (playing.IsCaptured)
            {
                playing.Feed(InputEvent.Scrolled((float)e.Delta.Y));
            }

            e.Handled = true;
            return;
        }

        ChordModifiers held = ViewportKeys.GetModifiers(e.KeyModifiers);
        // Shift turns some systems' wheel sideways.
        double turned = e.Delta.Y + e.Delta.X;
        if (ViewModel is not null && ViewModel.Scroll((float)turned * NotchesPerDelta, held))
        {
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
        if (ViewModel is { IsPlaying: true } && !IsStopKey(e))
        {
            e.Handled = true;
            return;
        }

        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        bool taken = false;
        ViewportKey? pressed = ViewportKeys.From(e.Key, e.PhysicalKey);
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is not null)
        {
            ChordModifiers held = ViewportKeys.GetHeld(e.KeyModifiers, e.Key, true);
            viewModel.HoldModifiers(held);
        }

        if (pressed is not null)
        {
            ViewportKey key = pressed.Value;
            bool firstPress = _keys.Add(key);
            if (viewModel is not null)
            {
                ChordModifiers modifiers = ViewportKeys.GetModifiers(e.KeyModifiers);
                if (!firstPress && (key == ViewportKey.Escape ||
                    viewModel.Tools.Bindings.Is(ViewportBindings.Edit, key, modifiers) ||
                    viewModel.Tools.Bindings.Is(ViewportBindings.SwitchMode, key, modifiers) ||
                    viewModel.Tools.Bindings.Is(ViewportBindings.SwitchModeBack, key, modifiers)))
                {
                    e.Handled = true;
                    return;
                }

                taken = viewModel.KeyPressed(key, _buttons, modifiers);
            }
        }

        // Alt alone would otherwise move focus to the window's access keys; Ctrl shortcuts the viewport didn't take (undo, save)
        // go on to the window.
        e.Handled = taken || !e.KeyModifiers.HasFlag(KeyModifiers.Control);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (ViewModel is { IsPlaying: true })
        {
            e.Handled = true;
            return;
        }

        ViewportKey? released = ViewportKeys.From(e.Key, e.PhysicalKey);
        if (released is not null)
        {
            _keys.Remove(released.Value);
        }

        ChordModifiers held = ViewportKeys.GetHeld(e.KeyModifiers, e.Key, false);
        ViewModel?.HoldModifiers(held);

        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        e.Handled = true;
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        _keys.Clear();
        _alt = false;
        ViewModel?.CancelTransform();
        ViewModel?.HoldModifiers(ChordModifiers.None);
    }

    /// <summary>
    /// A left press keeps what G, R or S did and a right press cancels it, as in Blender; the button is then held back from looking
    /// round and from the menu until it is let go. False when no transform runs or another button was pressed.
    /// </summary>
    private bool EndTransform(PointerPressedEventArgs e)
    {
        if (ViewModel is not { IsTransforming: true } viewModel)
        {
            return false;
        }

        PointerPoint point = e.GetCurrentPoint(this);
        PointerUpdateKind kind = point.Properties.PointerUpdateKind;
        if (kind == PointerUpdateKind.LeftButtonPressed)
        {
            viewModel.ConfirmTransform();
            _swallowed |= ViewportButtons.Left;
        }
        else if (kind == PointerUpdateKind.RightButtonPressed)
        {
            viewModel.CancelTransform();
            _swallowed |= ViewportButtons.Right;
        }
        else
        {
            return false;
        }

        e.Handled = true;
        return true;
    }

    private static ViewportButtons ToViewportButton(MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Left:
                return ViewportButtons.Left;
            case MouseButton.Middle:
                return ViewportButtons.Middle;
            case MouseButton.Right:
                return ViewportButtons.Right;
            default:
                return ViewportButtons.None;
        }
    }

    /// <summary>
    /// While a game played here holds the mouse and keys, every key goes to it before the window's own handling, Tab and the
    /// window's shortcuts too, wherever the focus is; Shift+F1 frees them and Shift+Escape stops the game.
    /// </summary>
    private void HandleCapturedKeyDown(object? sender, KeyEventArgs e)
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null || !viewModel.IsCaptured || IsStopKey(e))
        {
            return;
        }

        if (IsReleaseKey(e))
        {
            viewModel.Release();
            e.Handled = true;
            return;
        }

        viewModel.Feed(InputEvent.KeyDown(GameKeys.ToKey(e.PhysicalKey)));
        e.Handled = true;
    }

    private void HandleCapturedKeyUp(object? sender, KeyEventArgs e)
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null || !viewModel.IsCaptured)
        {
            return;
        }

        viewModel.Feed(InputEvent.KeyUp(GameKeys.ToKey(e.PhysicalKey)));
        e.Handled = true;
    }

    private void HandleCapturedTextInput(object? sender, TextInputEventArgs e)
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null || !viewModel.IsCaptured || e.Text is null)
        {
            return;
        }

        string text = e.Text;
        for (int index = 0; index < text.Length; index++)
        {
            viewModel.Feed(InputEvent.TextTyped(text[index]));
        }

        e.Handled = true;
    }

    /// <summary>Shift+Escape stops a game played in the viewport; every other key goes to the game.</summary>
    private static bool IsStopKey(KeyEventArgs e)
    {
        return e.Key == Key.Escape && e.KeyModifiers.HasFlag(KeyModifiers.Shift);
    }

    /// <summary>Shift+F1 frees the mouse and keys from the game played in the viewport, as in Unreal; a click in the viewport takes them again.</summary>
    private static bool IsReleaseKey(KeyEventArgs e)
    {
        return e.Key == Key.F1 && e.KeyModifiers.HasFlag(KeyModifiers.Shift);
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
        if (viewModel.MeshTools.CancelDrag())
        {
            return;
        }

        if (viewModel.IsArchitect || viewModel.IsDrawingBuilding)
        {
            List<MenuChoice> building = viewModel.ArchitectTools.GetMenu();
            AddUndoChoices(building, viewModel.Scene.History);
            EditorMenus.ShowOptions(this, building, MenuGrouping.Separators);
            return;
        }

        if (viewModel.IsMeshEntered)
        {
            List<MenuChoice> tools = [.. viewModel.MeshTools.GetMenu()];
            tools.Add(new MenuChoice("Leave", viewModel.LeaveTop, "Mesh", null, viewModel.LeaveGesture));
            AddUndoChoices(tools, viewModel.Scene.History);
            EditorMenus.ShowOptions(this, tools, MenuGrouping.Separators);
            return;
        }

        viewModel.SelectAt(pixel, size.Width, size.Height);
        if (viewModel.IsGreybox && viewModel.Selection.Selected is null)
        {
            Vector3 point = viewModel.FindAddPoint(pixel, size.Width, size.Height);
            List<MenuChoice> shapes = viewModel.GetGreyboxChoices(point);
            SearchMenu.Show(this, shapes, MenuGrouping.Separators);
            return;
        }

        MenuChoice add = EditorMenus.AddEntry(this);
        string? duplicateKey = viewModel.GetGesture(ViewportBindings.Duplicate);
        string? deleteKey = viewModel.GetGesture(ViewportBindings.Delete);
        string? frameKey = viewModel.GetGesture(ViewportBindings.Frame);
        MenuChoice duplicate = new MenuChoice("Duplicate", viewModel.DuplicateSelected, "Entity", "Duplicate", duplicateKey);
        MenuChoice delete = new MenuChoice("Delete", viewModel.DeleteSelected, "Entity", "Delete", deleteKey);
        MenuChoice frame = new MenuChoice("Frame Selected", viewModel.FrameSelected, "View", "Search", frameKey);
        List<MenuChoice> choices = [add, frame];
        if (viewModel.Selection.Selected is not null)
        {
            choices.Add(duplicate);
            choices.Add(delete);
        }

        viewModel.AddPropCommands(choices);
        AddUndoChoices(choices, viewModel.Scene.History);
        EditorMenus.ShowOptions(this, choices, MenuGrouping.Separators);
    }

    /// <summary>Opens the menus the mesh tools ask for at the mouse, such as Merge's (M), from the view model now shown.</summary>
    private void WatchMenus()
    {
        if (_menus is not null)
        {
            _menus.MenuRequested -= ShowMenu;
        }

        _menus = ViewModel?.MeshTools;
        if (_menus is not null)
        {
            _menus.MenuRequested += ShowMenu;
        }
    }

    private void ShowMenu(IReadOnlyList<MenuChoice> choices)
    {
        _keys.Clear();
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
        bool added = viewModel.DropAsset(asset, pixel, size.Width, size.Height);
        e.DragEffects = added ? DragDropEffects.Copy : DragDropEffects.None;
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

        _buttons = buttons & ~_swallowed;
        _alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        if (_lastPointer is { } last)
        {
            Point moved = point.Position - last;
            _mouseDelta += new Vector2((float)moved.X, (float)moved.Y);
        }

        _lastPointer = point.Position;
    }

    private async void Initialize()
    {
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is null)
        {
            return;
        }

        _running = true;
        await StartSharing(viewModel);
        _clock.Restart();
        QueueNextFrame();
    }

    /// <summary>Shows the frames through Avalonia's compositor where it can import the view's Vulkan images and semaphores.</summary>
    private async Task StartSharing(ViewportViewModel viewModel)
    {
        if (_surface is not null || !viewModel.Scene.View.CanShare)
        {
            return;
        }

        CompositionVisual? self = ElementComposition.GetElementVisual(this);
        if (self is null)
        {
            return;
        }

        Compositor compositor = self.Compositor;
        ICompositionGpuInterop? interop = await compositor.TryGetCompositionGpuInterop();
        if (interop is null)
        {
            return;
        }

        bool images = interop.SupportedImageHandleTypes.Contains(ImageHandleType);
        bool semaphores = interop.SupportedSemaphoreTypes.Contains(SemaphoreHandleType);
        if (!images || !semaphores)
        {
            return;
        }

        _interop = interop;
        _surface = compositor.CreateDrawingSurface();
        _visual = compositor.CreateSurfaceVisual();
        _visual.Surface = _surface;
        ElementComposition.SetElementChildVisual(this, _visual);
        _sharing = true;
    }

    private static string ImageHandleType
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return KnownPlatformGraphicsExternalImageHandleTypes.VulkanOpaqueNtHandle;
            }

            return KnownPlatformGraphicsExternalImageHandleTypes.VulkanOpaquePosixFileDescriptor;
        }
    }

    private static string SemaphoreHandleType
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return KnownPlatformGraphicsExternalSemaphoreHandleTypes.VulkanOpaqueNtHandle;
            }

            return KnownPlatformGraphicsExternalSemaphoreHandleTypes.VulkanOpaquePosixFileDescriptor;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        WatchMenus();
        if (this.IsAttachedToVisualTree() && !_running)
        {
            Initialize();
        }
    }

    /// <summary>How often a hidden viewport looks whether it is shown again.</summary>
    public static readonly TimeSpan HiddenInterval = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan SlowFrame = TimeSpan.FromMilliseconds(16);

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

    /// <summary>Queues the next frame after a while. Until then it counts as queued, or a resize would start a second loop beside this one.</summary>
    private void Pause(TimeSpan time)
    {
        _updateQueued = true;
        DispatcherTimer.RunOnce(EndPause, time, DispatcherPriority.Background);
    }

    private void EndPause()
    {
        _updateQueued = false;
        QueueNextFrame();
    }

    private void UpdateFrame(TimeSpan time)
    {
        _updateQueued = false;
        if (!_running)
        {
            return;
        }

        // Avalonia still reads the frame before: the next may only be drawn once it has released it.
        if (!_lastUpdate.IsCompleted)
        {
            QueueNextFrame();
            return;
        }

        if (_lastUpdate.IsFaulted)
        {
            AggregateException? fault = _lastUpdate.Exception;
            _lastUpdate = Task.CompletedTask;
            StopSharing(fault);
        }

        // Hidden behind another editor: nothing is drawn, and the loop only looks again now and then.
        if (!IsEffectivelyVisible || ViewModel is not { } viewModel)
        {
            _clock.Restart();
            Pause(HiddenInterval);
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
            catch (Exception exception)
            {
                // Whatever a frame threw, the next is asked for: one not caught here would end the loop, and the view would stand still.
                viewModel.TellFailedFrame(exception);
            }
        }

        // A picture that took longer than the display shows one is followed by a pause half as long, or the panels never get their turn.
        TimeSpan took = _clock.Elapsed;
        if (took > SlowFrame)
        {
            Pause(took / 2);
            return;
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

    /// <summary>A cross over the view while a mesh tool chosen on the rail waits for its click.</summary>
    private void ShowToolCursor(bool shows)
    {
        if (shows == _showsToolCursor)
        {
            return;
        }

        _showsToolCursor = shows;
        if (!shows)
        {
            Cursor = Cursor.Default;
            return;
        }

        if (_toolCursor is null)
        {
            _toolCursor = new Cursor(StandardCursorType.Cross);
        }

        Cursor = _toolCursor;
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
        view.DrawnMood = viewModel.GetDrawnMood();
        double frameScaling = GetScaling();
        viewModel.UpdateCharacter(size.Width, size.Height, frameScaling);
        viewModel.UpdateArchitect(size.Width, size.Height, frameScaling);
        viewModel.MeshTools.Place(frameScaling);
        ShowToolCursor(viewModel.MeshTools.ShowsToolCursor);
        viewModel.BuildOverlay(view.Overlay, size.Height);
        string preview = viewModel.GetPreviewId();
        view.SetPreview(preview);
        if (_sharing)
        {
            DrawShared(viewModel, view);
            return;
        }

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

    /// <summary>Renders the frame into the view's shared texture and hands it to Avalonia, importing the texture again when it was made anew.</summary>
    private void DrawShared(ViewportViewModel viewModel, EditorView view)
    {
        bool made;
        bool handed;
        if (!view.RenderShared(viewModel.Camera, out made, out handed))
        {
            viewModel.StopPlaying();
            return;
        }

        if (!handed)
        {
            return;
        }

        SharedTexture? shared = view.Shared;
        if (shared is null || _surface is null || _visual is null)
        {
            return;
        }

        if (made)
        {
            Import(shared, view.Width, view.Height);
        }

        _visual.Size = new Avalonia.Vector(Bounds.Width, Bounds.Height);
        _lastUpdate = _surface.UpdateWithSemaphoresAsync(_image!, _ready!, _released!);
        _drawn = true;
        viewModel.FrameDrawn();
    }

    /// <summary>Imports the shared texture's memory and semaphores; Avalonia runs the import before any later update.</summary>
    private void Import(SharedTexture shared, int width, int height)
    {
        _ = DisposeImportsAsync();
        SharedHandles handles = shared.Export();
        PlatformGraphicsExternalImageVulkanProperties vulkan = new PlatformGraphicsExternalImageVulkanProperties();
        vulkan.Layout = SharedTexture.ImportLayout;
        PlatformGraphicsExternalImageProperties properties = new PlatformGraphicsExternalImageProperties();
        properties.Width = width;
        properties.Height = height;
        properties.Format = PlatformGraphicsExternalImageFormat.R8G8B8A8UNorm;
        properties.MemorySize = (ulong)handles.MemorySize;
        properties.TopLeftOrigin = true;
        properties.VulkanProperties = vulkan;
        ICompositionGpuInterop interop = _interop!;
        PlatformHandle memory = new PlatformHandle(handles.Memory, ImageHandleType);
        PlatformHandle ready = new PlatformHandle(handles.Ready, SemaphoreHandleType);
        PlatformHandle released = new PlatformHandle(handles.Released, SemaphoreHandleType);
        _image = interop.ImportImage(memory, properties);
        _ready = interop.ImportSemaphore(ready);
        _released = interop.ImportSemaphore(released);
        if (OperatingSystem.IsWindows())
        {
            CloseAfterImport(_image.ImportCompleted, handles.Memory);
            CloseAfterImport(_ready.ImportCompleted, handles.Ready);
            CloseAfterImport(_released.ImportCompleted, handles.Released);
        }
    }

    /// <summary>Goes back to reading frames into a bitmap after Avalonia failed an update, and says why.</summary>
    private void StopSharing(AggregateException? fault)
    {
        _sharing = false;
        ElementComposition.SetElementChildVisual(this, null);
        _ = DisposeImportsAsync();
        ViewportViewModel? viewModel = ViewModel;
        if (viewModel is not null && fault is not null && fault.InnerException is not null)
        {
            viewModel.Status = fault.InnerException.Message;
        }
    }

    private async Task DisposeImportsAsync()
    {
        ICompositionImportedGpuImage? image = _image;
        ICompositionImportedGpuSemaphore? ready = _ready;
        ICompositionImportedGpuSemaphore? released = _released;
        _image = null;
        _ready = null;
        _released = null;
        if (image is not null)
        {
            await image.DisposeAsync();
        }

        if (ready is not null)
        {
            await ready.DisposeAsync();
        }

        if (released is not null)
        {
            await released.DisposeAsync();
        }
    }

    /// <summary>Importing an NT handle doesn't take it over the way importing a file descriptor does, so ours is closed once Avalonia has its own.</summary>
    private static async void CloseAfterImport(Task import, nint handle)
    {
        try
        {
            await import;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}

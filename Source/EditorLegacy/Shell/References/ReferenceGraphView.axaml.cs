using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Assets.References;
using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Menus;

namespace FlickerVoid.EditorLegacy.References;

/// <summary>
/// The references' canvas: the cards and wires of <see cref="ReferenceGraphViewModel"/>, panned and zoomed as the flow graph is,
/// with the file under a click or a double click chosen, put in the middle or opened.
/// </summary>
public partial class ReferenceGraphView : UserControl
{
    /// <summary>How far the mouse may move, in pixels, for a right-click to open the options menu rather than pan.</summary>
    private const double ClickSlop = 4;

    private Point? _panFrom;
    private bool _panned;
    private ReferenceGraphViewModel? _graph;

    public ReferenceGraphView()
    {
        InitializeComponent();
        Surface.AddHandler(PointerPressedEvent, HandleCanvasPressed, RoutingStrategies.Tunnel);
        Surface.PointerMoved += HandleCanvasMoved;
        Surface.PointerReleased += HandleCanvasReleased;
        Surface.PointerWheelChanged += HandleWheel;
        Surface.PropertyChanged += HandleSurfaceChanged;
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        AttachedToVisualTree += HandleOpened;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_graph is not null)
        {
            _graph.View.PropertyChanged -= HandleViewChanged;
            _graph.PropertyChanged -= HandleGraphChanged;
        }

        _graph = DataContext as ReferenceGraphViewModel;
        if (_graph is not null)
        {
            _graph.View.PropertyChanged += HandleViewChanged;
            _graph.PropertyChanged += HandleGraphChanged;
            ShowView();
        }
    }

    private void HandleOpened(object? sender, VisualTreeAttachmentEventArgs e) => FrameLater();

    /// <summary>Frames the cards once they are laid out: on opening, and each time another file stands in the middle.</summary>
    private void FrameLater() => Dispatcher.UIThread.Post(Frame, DispatcherPriority.Loaded);

    private void Frame() => _graph?.Frame(Surface.Bounds.Width, Surface.Bounds.Height);

    private void HandleFitClick(object? sender, RoutedEventArgs e) => Frame();

    private void HandleGraphChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReferenceGraphViewModel.Focus))
        {
            FrameLater();
        }
    }

    private void HandleViewChanged(object? sender, PropertyChangedEventArgs e) => ShowView();

    private void ShowView()
    {
        if (_graph?.View is not { } view)
        {
            return;
        }

        Matrix matrix = Matrix.CreateScale(view.Zoom, view.Zoom) * Matrix.CreateTranslation(view.OffsetX, view.OffsetY);
        Canvas.RenderTransform = new MatrixTransform(matrix);
    }

    private void HandleSurfaceChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty)
        {
            Map.ViewSize = Surface.Bounds.Size;
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (_graph is not { } graph)
        {
            return;
        }

        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.Control)
        {
            FindToggle.IsChecked = true;
            e.Handled = true;
        }
        else if (e.Source is TextBox)
        {
            return;
        }
        else if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.None)
        {
            Frame();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && graph.Selected?.Path is { } path)
        {
            graph.Open(path);
            e.Handled = true;
        }
        else if (e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt)
        {
            graph.Back();
            e.Handled = true;
        }
        else if (e.Key == Key.Right && e.KeyModifiers == KeyModifiers.Alt)
        {
            graph.Forward();
            e.Handled = true;
        }
    }

    private void HandleFindToggled(object? sender, RoutedEventArgs e)
    {
        if (FindToggle.IsChecked == true)
        {
            Dispatcher.UIThread.Post(() => FindBox.Focus(), DispatcherPriority.Loaded);
        }
        else
        {
            FindBox.Text = "";
        }
    }

    /// <summary>Enter goes to the next card whose name holds the text, and shows it.</summary>
    private void HandleFindKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            FindToggle.IsChecked = false;
            Surface.Focus();
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter || _graph is not { } graph)
        {
            return;
        }

        string text = FindBox.Text ?? "";
        if (graph.Find(text) is { } found)
        {
            ShowCard(graph, found);
        }

        e.Handled = true;
    }

    /// <summary>Pans the card into the middle of the canvas at the zoom it is at.</summary>
    private void ShowCard(ReferenceGraphViewModel graph, ReferenceNodeViewModel node)
    {
        double middleX = node.X + (node.Width / 2);
        double middleY = node.Y + (node.Height / 2);
        Core.Flows.FlowPoint at = graph.View.ToScreen(middleX, middleY);
        double screenX = (Surface.Bounds.Width / 2) - at.X;
        double screenY = (Surface.Bounds.Height / 2) - at.Y;
        graph.View.Pan(screenX, screenY);
    }

    private void HandleWheel(object? sender, PointerWheelEventArgs e)
    {
        Point screen = e.GetPosition(Surface);
        _graph?.View.ZoomAt(screen.X, screen.Y, e.Delta.Y);
        e.Handled = true;
    }

    private void HandleCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_graph is not { } graph)
        {
            return;
        }

        Surface.Focus();
        PointerPointProperties pressed = e.GetCurrentPoint(Surface).Properties;
        ReferenceNodeViewModel? node = FindNode(e.Source);
        if (pressed.IsRightButtonPressed || pressed.IsMiddleButtonPressed)
        {
            _panFrom = e.GetPosition(Surface);
            _panned = false;
            e.Pointer.Capture(Surface);
            if (pressed.IsRightButtonPressed && node is not null)
            {
                graph.Select(node);
            }

            e.Handled = true;
            return;
        }

        if (FindAncestor<Button>(e.Source) is not null)
        {
            return;
        }

        graph.Select(node);
        if (node is not null && e.ClickCount == 2)
        {
            Center(graph, node, e.Source);
        }

        e.Handled = node is not null;
    }

    /// <summary>A double click: a file, or a row of an open group, goes in the middle; a group's header folds it.</summary>
    private static void Center(ReferenceGraphViewModel graph, ReferenceNodeViewModel node, object? source)
    {
        if (FindAncestor<StyledElement>(source, static element => element.DataContext is ReferenceRowViewModel) is { DataContext: ReferenceRowViewModel row })
        {
            graph.Center(row.Path);
        }
        else if (node.IsGroup)
        {
            graph.ToggleGroup(node);
        }
        else if (!node.IsFocus)
        {
            graph.Center(node.Path);
        }
    }

    private void HandleCanvasMoved(object? sender, PointerEventArgs e)
    {
        if (_panFrom is not { } from || _graph is not { } graph)
        {
            return;
        }

        Point screen = e.GetPosition(Surface);
        Point moved = screen - from;
        if (_panned || Math.Abs(moved.X) > ClickSlop || Math.Abs(moved.Y) > ClickSlop)
        {
            _panned = true;
            graph.View.Pan(moved.X, moved.Y);
            _panFrom = screen;
        }
    }

    private void HandleCanvasReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_panFrom is null)
        {
            return;
        }

        bool clicked = !_panned && e.InitialPressMouseButton == MouseButton.Right;
        _panFrom = null;
        e.Pointer.Capture(null);
        if (clicked && _graph is { } graph)
        {
            IInputElement? under = Surface.InputHitTest(e.GetPosition(Surface));
            ShowOptions(graph, under);
        }
    }

    /// <summary>A right-click on a file's card or row: open it, put it in the middle, or show it in the content drawer.</summary>
    private void ShowOptions(ReferenceGraphViewModel graph, object? source)
    {
        string? path = FindAncestor<StyledElement>(source, static element => element.DataContext is ReferenceRowViewModel) is { DataContext: ReferenceRowViewModel row }
            ? row.Path
            : FindNode(source)?.Path;
        if (path is null)
        {
            return;
        }

        MenuChoice open = new("Open", () => graph.Open(path), Icon: "OpenExternal", Gesture: "Enter");
        MenuChoice center = new("References", () => graph.Center(path), Icon: "References", Gesture: "Alt+Shift+R");
        MenuChoice reveal = new("Show in Content", () => graph.Reveal(path), Icon: "ShowInFolder");
        EditorMenus.ShowOptions(Surface, [open, center, reveal], MenuGrouping.None);
    }

    /// <summary>The card under a pointer, from anything drawn on it.</summary>
    private ReferenceNodeViewModel? FindNode(object? source)
    {
        return FindAncestor<StyledElement>(source, static element => element.DataContext is ReferenceNodeViewModel)?.DataContext as ReferenceNodeViewModel;
    }

    private static T? FindAncestor<T>(object? source, Func<T, bool>? matches = null)
        where T : class
    {
        Visual? visual = source as Visual;
        while (visual is not null)
        {
            if (visual is T found && (matches is null || matches(found)))
            {
                return found;
            }

            if (visual is ReferenceGraphView)
            {
                return null;
            }

            visual = visual.GetVisualParent();
        }

        return null;
    }
}

using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Core.Menus;
using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// The Pose graph view's canvas (board 11): the setup's nodes, wires, notes and the pose pinned on a wire, with the tool rail
/// (select and move, pan, add the node chosen in Nodes, pin a pose, select in a box, note), the zoom pill and the Flow, Cost and
/// LOD modes. Dragging from a pin wires it, the wheel zooms, the right or middle button pans, a right-click opens the options for
/// what is under the mouse, F frames and Delete removes what is selected.
/// </summary>
public partial class SetupGraphCanvas : UserControl
{
    /// <summary>How far the mouse may move, in pixels, for a press to count as a click rather than a drag.</summary>
    private const double ClickSlop = 4;

    private SetupGraphNode? _dragged;
    private SetupCommentNode? _draggedComment;
    private bool _draggedCard;
    private SetupGraphNode? _wireFrom;
    private SetupGraphPin? _wireTo;
    private Point _dragStart;
    private FlowPoint _itemStart;
    private Point _pointer;
    private Point? _panFrom;
    private bool _panned;
    private bool _leftPan;
    private Point? _boxFrom;
    private FlowCanvasView? _view;
    private bool _framed;

    public SetupGraphCanvas()
    {
        InitializeComponent();
        Surface.AddHandler(PointerPressedEvent, HandleCanvasPressed, RoutingStrategies.Tunnel);
        Surface.PointerMoved += HandleCanvasMoved;
        Surface.PointerExited += HandleCanvasExited;
        Surface.PointerReleased += HandleCanvasReleased;
        Surface.PointerWheelChanged += HandleWheel;
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        Surface.SizeChanged += HandleSurfaceSized;
        UndoShortcuts.Attach(this, () => History);
    }

    private enum GraphTool
    {
        Select,
        Pan,
        Add,
        Watch,
        Box,
        Comment,
    }

    /// <summary>The setup file's undo and redo steps.</summary>
    public UndoHistory? History { get; set; }

    private SetupGraphViewModel? Graph => DataContext as SetupGraphViewModel;

    /// <summary>The tool chosen on the rail.</summary>
    private GraphTool Tool
    {
        get
        {
            if (PanTool.IsChecked == true)
            {
                return GraphTool.Pan;
            }

            if (AddTool.IsChecked == true)
            {
                return GraphTool.Add;
            }

            if (WatchTool.IsChecked == true)
            {
                return GraphTool.Watch;
            }

            if (BoxTool.IsChecked == true)
            {
                return GraphTool.Box;
            }

            return CommentTool.IsChecked == true ? GraphTool.Comment : GraphTool.Select;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _framed = false;
        if (_view is not null)
        {
            _view.PropertyChanged -= HandleViewChanged;
        }

        _view = Graph?.View;
        if (_view is not null)
        {
            _view.PropertyChanged += HandleViewChanged;
            ShowView();
        }
    }

    private static Point ToPoint(FlowPoint point) => new(point.X, point.Y);

    /// <summary>A new node with its header's middle at the point.</summary>
    private static void AddNodeAt(SetupGraphViewModel graph, string type, Point point)
    {
        double x = point.X - (SetupGraphNode.Width / 2);
        double y = point.Y - (SetupGraphNode.HeaderHeight / 2);
        graph.AddNode(type, Math.Round(x), Math.Round(y));
    }

    /// <summary>Tells the graph the view's size, and frames the graph the first time the view has one, as it opens hidden.</summary>
    private void HandleSurfaceSized(object? sender, SizeChangedEventArgs e)
    {
        Graph?.SetViewSize(e.NewSize.Width, e.NewSize.Height);
        if (!_framed && e.NewSize.Width > 0 && e.NewSize.Height > 0)
        {
            _framed = true;
            Frame();
        }
    }

    private void Frame()
    {
        Graph?.FrameSelected(Surface.Bounds.Width, Surface.Bounds.Height);
    }

    private void HandleViewChanged(object? sender, PropertyChangedEventArgs e) => ShowView();

    private void ShowView()
    {
        if (_view is not { } view)
        {
            return;
        }

        Matrix matrix = Matrix.CreateScale(view.Zoom, view.Zoom) * Matrix.CreateTranslation(view.OffsetX, view.OffsetY);
        Canvas.RenderTransform = new MatrixTransform(matrix);
    }

    private void HandleZoomOutClick(object? sender, RoutedEventArgs e) => ZoomAtMiddle(-1);

    private void HandleZoomInClick(object? sender, RoutedEventArgs e) => ZoomAtMiddle(1);

    private void HandleFitClick(object? sender, RoutedEventArgs e) => Frame();

    private void HandleUnpinClick(object? sender, RoutedEventArgs e) => Graph?.Watch(null);

    private void ZoomAtMiddle(double steps)
    {
        Graph?.View.ZoomAt(Surface.Bounds.Width / 2, Surface.Bounds.Height / 2, steps);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox || Graph is not { } graph)
        {
            return;
        }

        if (e.Key == Key.A && e.KeyModifiers == KeyModifiers.Shift)
        {
            ShowAddMenu(graph, _pointer);
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Delete)
        {
            graph.RemoveSelected();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && (_wireFrom is not null || _wireTo is not null))
        {
            StopWiring();
            e.Handled = true;
            return;
        }

        GraphTool? tool = e.Key switch
        {
            Key.V => GraphTool.Select,
            Key.H => GraphTool.Pan,
            Key.A => GraphTool.Add,
            Key.P => GraphTool.Watch,
            Key.B => GraphTool.Box,
            Key.C => GraphTool.Comment,
            _ => null,
        };

        if (tool is { } chosen)
        {
            SetTool(chosen);
            e.Handled = true;
        }
        else if (e.Key == Key.F)
        {
            Frame();
            e.Handled = true;
        }
    }

    private void HandleWheel(object? sender, PointerWheelEventArgs e)
    {
        Point screen = e.GetPosition(Surface);
        Graph?.View.ZoomAt(screen.X, screen.Y, e.Delta.Y);
        e.Handled = true;
    }

    private void HandleCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Graph is not { } graph || e.Source is TextBox || IsInside<Button>(e.Source))
        {
            return;
        }

        Surface.Focus();
        Point point = e.GetPosition(Canvas);
        Point screen = e.GetPosition(Surface);
        PointerPointProperties pressed = e.GetCurrentPoint(Surface).Properties;
        bool panning = pressed.IsRightButtonPressed || pressed.IsMiddleButtonPressed || (pressed.IsLeftButtonPressed && Tool == GraphTool.Pan);
        if (panning)
        {
            _panFrom = screen;
            _panned = false;
            _leftPan = pressed.IsLeftButtonPressed;
            e.Pointer.Capture(Surface);
            e.Handled = true;
            return;
        }

        if (!pressed.IsLeftButtonPressed)
        {
            return;
        }

        e.Handled = true;
        SetupGraphNode? node = Find<SetupGraphNode>(e.Source);
        SetupGraphWire? wire = node is null ? graph.FindWire(point.X, point.Y) : null;
        switch (Tool)
        {
            case GraphTool.Add:
                if (graph.ChosenType is { } chosen)
                {
                    AddNodeAt(graph, chosen.Type, point);
                }
                else
                {
                    ShowAddMenu(graph, point);
                }

                return;
            case GraphTool.Comment:
                AddCommentAt(graph, point);
                return;
            case GraphTool.Watch:
                SetupGraphNode? watched = node ?? wire?.From;
                graph.Watch(watched == graph.Watched?.Node ? null : watched);
                return;
            case GraphTool.Box:
                StartBox(screen, e.Pointer);
                return;
        }

        if (Find<SetupWatchedPose>(e.Source) is { } card)
        {
            _draggedCard = true;
            _dragStart = point;
            _itemStart = new FlowPoint(card.X, card.Y);
            e.Pointer.Capture(Surface);
            return;
        }

        if (graph.FindPin(point.X, point.Y) is { } pin)
        {
            StartWiring(graph, pin, e.Pointer);
            return;
        }

        if (Find<SetupCommentNode>(e.Source) is { } comment)
        {
            _draggedComment = comment;
            History?.BeginGroup("Move note");
            _dragStart = point;
            _itemStart = new FlowPoint(comment.X, comment.Y);
            e.Pointer.Capture(Surface);
            return;
        }

        if (node is not null)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                graph.ToggleSelected(node);
                return;
            }

            if (node.IsSelected)
            {
                graph.ShowInTab(node);
            }
            else
            {
                graph.Select(node);
            }

            _dragged = node;
            History?.BeginGroup($"Move {node.Title}");
            _dragStart = point;
            _itemStart = new FlowPoint(node.X, node.Y);
            e.Pointer.Capture(Surface);
            return;
        }

        if (wire is not null)
        {
            graph.SelectWire(wire);
            return;
        }

        graph.Select(null);
        StartBox(screen, e.Pointer);
    }

    private void HandleCanvasMoved(object? sender, PointerEventArgs e)
    {
        Point point = e.GetPosition(Canvas);
        Point screen = e.GetPosition(Surface);
        Point last = _pointer;
        _pointer = point;
        if (_panFrom is { } from && Graph is { } panned)
        {
            Point moved = screen - from;
            if (_panned || Math.Abs(moved.X) > ClickSlop || Math.Abs(moved.Y) > ClickSlop)
            {
                _panned = true;
                panned.View.Pan(moved.X, moved.Y);
                _panFrom = screen;
            }
        }
        else if (_dragged is not null && Graph is { } graph)
        {
            graph.MoveSelected(point.X - last.X, point.Y - last.Y);
        }
        else if (_draggedComment is { } comment && Graph is { } noted)
        {
            double x = _itemStart.X + point.X - _dragStart.X;
            double y = _itemStart.Y + point.Y - _dragStart.Y;
            noted.MoveComment(comment, x, y);
        }
        else if (_draggedCard && Graph is { } carded)
        {
            double x = _itemStart.X + point.X - _dragStart.X;
            double y = _itemStart.Y + point.Y - _dragStart.Y;
            carded.MoveWatched(x, y);
        }
        else if (_wireFrom is { Output: { } output })
        {
            Wires.SetPending(ToPoint(output.Point), point);
        }
        else if (_wireTo is { } input)
        {
            Wires.SetPending(point, ToPoint(input.Point));
        }
        else if (_boxFrom is { } corner)
        {
            ShowBox(corner, screen);
        }
        else
        {
            Graph?.Hover(point.X, point.Y);
        }
    }

    private void HandleCanvasExited(object? sender, PointerEventArgs e) => Graph?.Unhover();

    private void HandleCanvasReleased(object? sender, PointerReleasedEventArgs e)
    {
        Point point = e.GetPosition(Canvas);
        if (_panFrom is not null)
        {
            bool clicked = !_panned && !_leftPan && e.InitialPressMouseButton == MouseButton.Right;
            _panFrom = null;
            e.Pointer.Capture(null);
            if (clicked && Graph is { } options)
            {
                IInputElement? under = Surface.InputHitTest(e.GetPosition(Surface));
                ShowOptionsAt(options, point, under);
            }

            return;
        }

        if (Graph is not { } graph)
        {
            return;
        }

        if (_wireFrom is not null || _wireTo is not null)
        {
            FinishWiring(graph, point);
        }

        if (_boxFrom is { } corner)
        {
            FlowPoint first = graph.View.ToCanvas(corner.X, corner.Y);
            Point screen = e.GetPosition(Surface);
            FlowPoint second = graph.View.ToCanvas(screen.X, screen.Y);
            SelectBox.IsVisible = false;
            _boxFrom = null;
            if (Math.Abs(screen.X - corner.X) > ClickSlop || Math.Abs(screen.Y - corner.Y) > ClickSlop)
            {
                graph.SelectIn(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y), Math.Max(first.X, second.X), Math.Max(first.Y, second.Y));
            }
        }

        if (_dragged is { } dragged)
        {
            if (dragged.X != _itemStart.X || dragged.Y != _itemStart.Y)
            {
                graph.EndMove();
            }

            History?.EndGroup();
        }

        if (_draggedComment is { } comment)
        {
            if (comment.X != _itemStart.X || comment.Y != _itemStart.Y)
            {
                graph.EndMove();
            }

            History?.EndGroup();
        }

        _dragged = null;
        _draggedComment = null;
        _draggedCard = false;
        e.Pointer.Capture(null);
    }

    /// <summary>
    /// Starts a wire from an output, or toward an input: a wired input's wire is picked up from its output, to be dropped on another
    /// pin or let go of to remove it.
    /// </summary>
    private void StartWiring(SetupGraphViewModel graph, SetupGraphPin pin, IPointer pointer)
    {
        if (pin.IsOutput)
        {
            _wireFrom = pin.Node;
        }
        else if (graph.Wires.FirstOrDefault(wire => wire.Input == pin) is { } wire)
        {
            _wireFrom = wire.From;
            graph.Disconnect(wire);
        }
        else
        {
            _wireTo = pin;
        }

        pointer.Capture(Surface);
    }

    /// <summary>Wires to the pin under the point, else to the first pin of the node under it that takes what is dragged.</summary>
    private void FinishWiring(SetupGraphViewModel graph, Point point)
    {
        SetupGraphNode? from = _wireFrom;
        SetupGraphPin? to = _wireTo;
        StopWiring();
        SetupGraphPin? pin = graph.FindPin(point.X, point.Y);
        SetupGraphNode? node = graph.FindAt(point.X, point.Y);
        if (from is not null)
        {
            if (pin is { IsOutput: false })
            {
                graph.Connect(from, pin.Node, pin.Name);
            }
            else if (node is not null && FindFreePin(node, from.Node.Output) is { } free)
            {
                graph.Connect(from, node, free.Name);
            }

            return;
        }

        SetupGraphNode? source = pin is { IsOutput: true } ? pin.Node : node;
        if (to is not null && source is not null)
        {
            graph.Connect(source, to.Node, to.Name);
        }
    }

    /// <summary>The node's first unwired pin of the kind, else its first of the kind, hidden ones included.</summary>
    private static GraphPin? FindFreePin(SetupGraphNode node, PinKind kind)
    {
        IEnumerable<GraphPin> fitting = node.AllPins.Where(pin => pin.Kind == kind);
        foreach (GraphPin pin in fitting)
        {
            if (node.FindInput(pin.Name) is not { IsLinked: true })
            {
                return pin;
            }
        }

        return fitting.Cast<GraphPin?>().FirstOrDefault();
    }

    private void StopWiring()
    {
        _wireFrom = null;
        _wireTo = null;
        Wires.SetPending(null, _pointer);
    }

    private void StartBox(Point screen, IPointer pointer)
    {
        _boxFrom = screen;
        ShowBox(screen, screen);
        pointer.Capture(Surface);
    }

    private void ShowBox(Point first, Point second)
    {
        double left = Math.Min(first.X, second.X);
        double top = Math.Min(first.Y, second.Y);
        SelectBox.Margin = new Thickness(left, top, 0, 0);
        SelectBox.Width = Math.Abs(second.X - first.X);
        SelectBox.Height = Math.Abs(second.Y - first.Y);
        SelectBox.IsVisible = true;
    }

    private void AddCommentAt(SetupGraphViewModel graph, Point point)
    {
        graph.AddComment(Math.Round(point.X), Math.Round(point.Y));
        Dispatcher.UIThread.Post(FocusNewComment, DispatcherPriority.Loaded);
    }

    /// <summary>Puts the caret in the note just added, to type it.</summary>
    private void FocusNewComment()
    {
        if (Graph?.Comments.LastOrDefault() is not { } comment)
        {
            return;
        }

        foreach (TextBox box in Canvas.GetVisualDescendants().OfType<TextBox>())
        {
            if (box.DataContext == comment)
            {
                box.Focus();
                return;
            }
        }
    }

    private void ShowAddMenu(SetupGraphViewModel graph, Point point)
    {
        double x = Math.Round(point.X - (SetupGraphNode.Width / 2));
        double y = Math.Round(point.Y - (SetupGraphNode.HeaderHeight / 2));
        IReadOnlyList<MenuChoice> choices = graph.GetAddChoices(x, y);
        EditorMenus.ShowOptions(Surface, choices, MenuGrouping.Submenus);
    }

    private void SetTool(GraphTool tool)
    {
        SelectTool.IsChecked = tool == GraphTool.Select;
        PanTool.IsChecked = tool == GraphTool.Pan;
        AddTool.IsChecked = tool == GraphTool.Add;
        WatchTool.IsChecked = tool == GraphTool.Watch;
        BoxTool.IsChecked = tool == GraphTool.Box;
        CommentTool.IsChecked = tool == GraphTool.Comment;
    }

    /// <summary>Keeps one tool lit: the one pressed, even when it was lit already.</summary>
    private void HandleToolClick(object? sender, RoutedEventArgs e)
    {
        GraphTool tool = GraphTool.Select;
        if (sender == PanTool)
        {
            tool = GraphTool.Pan;
        }
        else if (sender == AddTool)
        {
            tool = GraphTool.Add;
        }
        else if (sender == WatchTool)
        {
            tool = GraphTool.Watch;
        }
        else if (sender == BoxTool)
        {
            tool = GraphTool.Box;
        }
        else if (sender == CommentTool)
        {
            tool = GraphTool.Comment;
        }

        SetTool(tool);
    }

    /// <summary>A right-click that didn't pan: the options for the node, wire or note under the mouse, or the Add menu.</summary>
    private void ShowOptionsAt(SetupGraphViewModel graph, Point point, object? source)
    {
        List<MenuChoice> choices = [];
        SetupGraphWire? wire = graph.FindWire(point.X, point.Y);
        if (Find<SetupGraphNode>(source) is { } node)
        {
            if (!node.IsSelected)
            {
                graph.Select(node);
            }

            string pin = node.IsWatched ? "Unpin Pose" : "Pin Pose";
            choices.Add(new MenuChoice(pin, () => graph.Watch(node.IsWatched ? null : node), Icon: "Pin"));
            choices.Add(new MenuChoice("Delete", graph.RemoveSelected, "Edit", "Delete", "Delete"));
        }
        else if (Find<SetupCommentNode>(source) is { } comment)
        {
            choices.Add(new MenuChoice("Delete", () => graph.Remove(comment), Icon: "Delete"));
        }
        else if (wire is not null)
        {
            graph.SelectWire(wire);
            choices.Add(new MenuChoice("Pin Pose", () => graph.Watch(wire.From), Icon: "Pin"));
            choices.Add(new MenuChoice("Delete", () => graph.Disconnect(wire), "Edit", "Delete", "Delete"));
        }
        else
        {
            ShowAddMenu(graph, point);
            return;
        }

        EditorMenus.ShowOptions(Surface, choices, MenuGrouping.Separators);
    }

    private bool IsInside<T>(object? source)
        where T : class
    {
        Visual? visual = source as Visual;
        while (visual is not null && visual != Surface)
        {
            if (visual is T)
            {
                return true;
            }

            visual = visual.GetVisualParent();
        }

        return false;
    }

    /// <summary>The item of type <typeparamref name="T"/> drawn under a pointer, from anything inside it.</summary>
    private T? Find<T>(object? source)
        where T : class
    {
        Visual? visual = source as Visual;
        while (visual is not null && visual != Canvas)
        {
            if (visual is StyledElement { DataContext: T item })
            {
                return item;
            }

            visual = visual.GetVisualParent();
        }

        return null;
    }
}

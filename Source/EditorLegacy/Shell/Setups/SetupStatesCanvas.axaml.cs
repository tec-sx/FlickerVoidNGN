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
using FlickerVoid.EditorLegacy.Core.Undo;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// The States view's canvas (board 10): a machine's states, groups, notes and transitions, with the tool rail (select and move,
/// pan, add a state, draw a transition, group, note) and the zoom pill. The wheel zooms, the right or middle button pans, a
/// right-click opens the options for what is under the mouse, F frames and Delete removes what is selected.
/// </summary>
public partial class SetupStatesCanvas : UserControl
{
    /// <summary>How far the mouse may move, in pixels, for a press to count as a click rather than a drag.</summary>
    private const double ClickSlop = 4;

    private SetupStateNode? _dragged;
    private SetupCommentNode? _draggedComment;
    private SetupStateNode? _connecting;
    private Point _dragStart;
    private FlowPoint _itemStart;
    private Point _pointer;
    private Point? _panFrom;
    private bool _panned;
    private bool _leftPan;
    private Point? _boxFrom;
    private bool _arrowChosen;
    private FlowCanvasView? _view;
    private SetupStatesViewModel? _states;

    public SetupStatesCanvas()
    {
        InitializeComponent();
        Surface.AddHandler(PointerPressedEvent, HandleCanvasPressed, RoutingStrategies.Tunnel);
        Surface.PointerMoved += HandleCanvasMoved;
        Surface.PointerReleased += HandleCanvasReleased;
        Surface.PointerWheelChanged += HandleWheel;
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        AttachedToVisualTree += HandleOpened;
        UndoShortcuts.Attach(this, () => History);
    }

    private enum SetupTool
    {
        Select,
        Pan,
        Add,
        Connect,
        Group,
        Comment,
    }

    /// <summary>The setup file's undo and redo steps.</summary>
    public UndoHistory? History { get; set; }

    private SetupStatesViewModel? States => DataContext as SetupStatesViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_view is not null)
        {
            _view.PropertyChanged -= HandleViewChanged;
        }

        if (_states is not null)
        {
            _states.PropertyChanged -= HandleStatesChanged;
        }

        _states = States;
        if (_states is not null)
        {
            _states.PropertyChanged += HandleStatesChanged;
        }

        _view = _states?.View;
        if (_view is not null)
        {
            _view.PropertyChanged += HandleViewChanged;
            ShowView();
        }
    }

    /// <summary>Frames the machine shown when another is chosen.</summary>
    private void HandleStatesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupStatesViewModel.Machine))
        {
            Dispatcher.UIThread.Post(Frame, DispatcherPriority.Loaded);
        }
    }

    private void HandleOpened(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Dispatcher.UIThread.Post(Frame, DispatcherPriority.Loaded);
    }

    private void Frame()
    {
        States?.FrameSelected(Surface.Bounds.Width, Surface.Bounds.Height);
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

    private void ZoomAtMiddle(double steps)
    {
        States?.View.ZoomAt(Surface.Bounds.Width / 2, Surface.Bounds.Height / 2, steps);
    }

    /// <summary>The tool chosen on the rail.</summary>
    private SetupTool Tool
    {
        get
        {
            if (PanTool.IsChecked == true)
            {
                return SetupTool.Pan;
            }

            if (AddTool.IsChecked == true)
            {
                return SetupTool.Add;
            }

            if (ConnectTool.IsChecked == true)
            {
                return SetupTool.Connect;
            }

            if (GroupTool.IsChecked == true)
            {
                return SetupTool.Group;
            }

            return CommentTool.IsChecked == true ? SetupTool.Comment : SetupTool.Select;
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox || States is not { } states)
        {
            return;
        }

        if (e.Key == Key.A && e.KeyModifiers == KeyModifiers.Shift)
        {
            AddStateAt(states, _pointer);
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.Delete)
        {
            DeleteSelected();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && _connecting is not null)
        {
            _connecting = null;
            Arrows.SetPending(null, _pointer);
            e.Handled = true;
            return;
        }

        SetupTool? tool = e.Key switch
        {
            Key.V => SetupTool.Select,
            Key.H => SetupTool.Pan,
            Key.T => SetupTool.Connect,
            Key.G => SetupTool.Group,
            Key.C => SetupTool.Comment,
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
        States?.View.ZoomAt(screen.X, screen.Y, e.Delta.Y);
        e.Handled = true;
    }

    private void HandleCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        if (States is not { } states || e.Source is TextBox)
        {
            return;
        }

        Surface.Focus();
        Point point = e.GetPosition(Canvas);
        Point screen = e.GetPosition(Surface);
        PointerPointProperties pressed = e.GetCurrentPoint(Surface).Properties;
        bool panning = pressed.IsRightButtonPressed || pressed.IsMiddleButtonPressed || (pressed.IsLeftButtonPressed && Tool == SetupTool.Pan);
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

        if (_connecting is not null)
        {
            FinishConnecting(states, point);
            e.Handled = true;
            return;
        }

        SetupStateNode? state = Find<SetupStateNode>(e.Source);
        switch (Tool)
        {
            case SetupTool.Add:
                AddStateAt(states, point);
                e.Handled = true;
                return;
            case SetupTool.Comment:
                AddCommentAt(states, point);
                e.Handled = true;
                return;
            case SetupTool.Group:
                _boxFrom = screen;
                ShowBox(screen, screen);
                e.Pointer.Capture(Surface);
                e.Handled = true;
                return;
            case SetupTool.Connect:
                if (state is not null)
                {
                    StartConnecting(state, e.Pointer);
                }

                e.Handled = true;
                return;
        }

        if (Find<SetupArrow>(e.Source) is { } arrow)
        {
            states.Select(arrow);
            _arrowChosen = true;
            e.Handled = true;
            return;
        }

        if (Find<SetupCommentNode>(e.Source) is { } comment)
        {
            _draggedComment = comment;
            History?.BeginGroup("Move note");
            _dragStart = point;
            _itemStart = new FlowPoint(comment.X, comment.Y);
            e.Pointer.Capture(Surface);
            e.Handled = true;
            return;
        }

        if (state is not null)
        {
            states.Select(state);
            _arrowChosen = false;
            _dragged = state;
            History?.BeginGroup($"Move {state.Name}");
            _dragStart = point;
            _itemStart = new FlowPoint(state.X, state.Y);
            e.Pointer.Capture(Surface);
            e.Handled = true;
            return;
        }

        if (Find<SetupGroupBox>(e.Source) is null)
        {
            states.Select((SetupStateNode?)null);
            _arrowChosen = false;
        }
    }

    private void HandleCanvasMoved(object? sender, PointerEventArgs e)
    {
        Point point = e.GetPosition(Canvas);
        Point screen = e.GetPosition(Surface);
        _pointer = point;
        if (_panFrom is { } from && States is { } panned)
        {
            Point moved = screen - from;
            if (_panned || Math.Abs(moved.X) > ClickSlop || Math.Abs(moved.Y) > ClickSlop)
            {
                _panned = true;
                panned.View.Pan(moved.X, moved.Y);
                _panFrom = screen;
            }
        }
        else if (_dragged is { } state && States is { } states)
        {
            double x = _itemStart.X + point.X - _dragStart.X;
            double y = _itemStart.Y + point.Y - _dragStart.Y;
            states.MoveState(state, x, y);
        }
        else if (_draggedComment is { } comment && States is { } noted)
        {
            double x = _itemStart.X + point.X - _dragStart.X;
            double y = _itemStart.Y + point.Y - _dragStart.Y;
            noted.MoveComment(comment, x, y);
        }
        else if (_connecting is { } start)
        {
            Point leaving = new(start.X + SetupStateNode.Width, start.CenterY);
            Arrows.SetPending(leaving, point);
        }
        else if (_boxFrom is { } corner)
        {
            ShowBox(corner, screen);
        }
    }

    private void HandleCanvasReleased(object? sender, PointerReleasedEventArgs e)
    {
        Point point = e.GetPosition(Canvas);
        if (_panFrom is not null)
        {
            bool clicked = !_panned && !_leftPan && e.InitialPressMouseButton == MouseButton.Right;
            _panFrom = null;
            e.Pointer.Capture(null);
            if (clicked && States is { } options)
            {
                IInputElement? under = Surface.InputHitTest(e.GetPosition(Surface));
                ShowOptionsAt(options, point, under);
            }

            return;
        }

        if (_connecting is { } from && States is { } states && states.FindAt(point.X, point.Y) != from)
        {
            FinishConnecting(states, point);
        }

        if (_boxFrom is { } corner && States is { } grouped)
        {
            FlowPoint first = grouped.View.ToCanvas(corner.X, corner.Y);
            Point screen = e.GetPosition(Surface);
            FlowPoint second = grouped.View.ToCanvas(screen.X, screen.Y);
            GroupBox.IsVisible = false;
            _boxFrom = null;
            grouped.Group(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y), Math.Max(first.X, second.X), Math.Max(first.Y, second.Y));
        }

        if (_dragged is not null || _draggedComment is not null)
        {
            bool moved = _dragged is { } dragged ? dragged.X != _itemStart.X || dragged.Y != _itemStart.Y : _draggedComment!.X != _itemStart.X || _draggedComment.Y != _itemStart.Y;
            if (moved)
            {
                States?.EndMove();
            }

            History?.EndGroup();
        }

        _dragged = null;
        _draggedComment = null;
        e.Pointer.Capture(null);
    }

    private void StartConnecting(SetupStateNode state, IPointer? pointer)
    {
        _connecting = state;
        pointer?.Capture(Surface);
        Point from = new(state.X + SetupStateNode.Width, state.CenterY);
        Arrows.SetPending(from, _pointer);
    }

    /// <summary>Draws the transition being drawn to the state under the point, if any, and stops drawing it.</summary>
    private void FinishConnecting(SetupStatesViewModel states, Point point)
    {
        SetupStateNode? from = _connecting;
        _connecting = null;
        Arrows.SetPending(null, point);
        SetupStateNode? to = states.FindAt(point.X, point.Y);
        if (from is not null && to is not null && to != from)
        {
            states.Connect(from, to);
            _arrowChosen = true;
        }
    }

    private void ShowBox(Point first, Point second)
    {
        double left = Math.Min(first.X, second.X);
        double top = Math.Min(first.Y, second.Y);
        GroupBox.Margin = new Thickness(left, top, 0, 0);
        GroupBox.Width = Math.Abs(second.X - first.X);
        GroupBox.Height = Math.Abs(second.Y - first.Y);
        GroupBox.IsVisible = true;
    }

    /// <summary>A new state with its header's middle at the point.</summary>
    private static void AddStateAt(SetupStatesViewModel states, Point point)
    {
        double x = point.X - (SetupStateNode.Width / 2);
        double y = point.Y - (SetupStateNode.HeaderHeight / 2);
        states.AddState(Math.Round(x), Math.Round(y));
    }

    private void AddCommentAt(SetupStatesViewModel states, Point point)
    {
        states.AddComment(Math.Round(point.X), Math.Round(point.Y));
        Dispatcher.UIThread.Post(FocusNewComment, DispatcherPriority.Loaded);
    }

    /// <summary>Puts the caret in the note just added, to type it.</summary>
    private void FocusNewComment()
    {
        if (States?.Comments.LastOrDefault() is not { } comment)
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

    private void SetTool(SetupTool tool)
    {
        SelectTool.IsChecked = tool == SetupTool.Select;
        PanTool.IsChecked = tool == SetupTool.Pan;
        AddTool.IsChecked = tool == SetupTool.Add;
        ConnectTool.IsChecked = tool == SetupTool.Connect;
        GroupTool.IsChecked = tool == SetupTool.Group;
        CommentTool.IsChecked = tool == SetupTool.Comment;
    }

    /// <summary>Keeps one tool lit: the one pressed, even when it was lit already.</summary>
    private void HandleToolClick(object? sender, RoutedEventArgs e)
    {
        SetupTool tool = SetupTool.Select;
        if (sender == PanTool)
        {
            tool = SetupTool.Pan;
        }
        else if (sender == AddTool)
        {
            tool = SetupTool.Add;
        }
        else if (sender == ConnectTool)
        {
            tool = SetupTool.Connect;
        }
        else if (sender == GroupTool)
        {
            tool = SetupTool.Group;
        }
        else if (sender == CommentTool)
        {
            tool = SetupTool.Comment;
        }

        SetTool(tool);
    }

    private void DeleteSelected()
    {
        if (States is not { } states)
        {
            return;
        }

        if (_arrowChosen && states.SelectedTransition is { } transition)
        {
            states.Remove(transition.Transition);
            _arrowChosen = false;
        }
        else if (states.SelectedState is { } state)
        {
            states.Remove(state);
        }
    }

    /// <summary>A right-click that didn't pan: the options for the arrow, state, note, group or empty canvas under the mouse.</summary>
    private void ShowOptionsAt(SetupStatesViewModel states, Point point, object? source)
    {
        List<MenuChoice> choices = [];
        if (Find<SetupArrow>(source) is { } arrow)
        {
            states.Select(arrow);
            _arrowChosen = true;
            choices.Add(new MenuChoice("Delete", () => states.Remove(arrow.Transition), Icon: "Delete", Gesture: "Delete"));
        }
        else if (Find<SetupStateNode>(source) is { } state)
        {
            states.Select(state);
            _arrowChosen = false;
            choices.Add(new MenuChoice("Add Transition", () => StartConnecting(state, null), Icon: "CornerDownRight"));
            choices.Add(new MenuChoice("Start Here", () => states.SetEntry(state), Icon: "Flag"));
            choices.Add(new MenuChoice("Delete", () => states.Remove(state), "Edit", "Delete", "Delete"));
        }
        else if (Find<SetupCommentNode>(source) is { } comment)
        {
            choices.Add(new MenuChoice("Delete", () => states.Remove(comment), Icon: "Delete"));
        }
        else
        {
            choices.Add(new MenuChoice("Add State", () => AddStateAt(states, point), Icon: "CirclePlus", Gesture: EditorMenus.AddGesture));
            choices.Add(new MenuChoice("Add Note", () => AddCommentAt(states, point), Icon: "Comment"));
            if (Find<SetupGroupBox>(source) is { } group)
            {
                choices.Add(new MenuChoice("Ungroup", () => states.Ungroup(group.Name), "Group", "Group"));
            }
        }

        EditorMenus.ShowOptions(Surface, choices, MenuGrouping.Separators);
    }

    /// <summary>The group's name box: Enter or leaving it renames the group, Escape puts its name back.</summary>
    private void HandleGroupNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            Surface.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && box.DataContext is SetupGroupBox group)
        {
            box.Text = group.Name;
            Surface.Focus();
            e.Handled = true;
        }
    }

    private void HandleGroupNameLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: SetupGroupBox group } box && States is { } states && box.Text is { } text && text != group.Name)
        {
            if (!states.RenameGroup(group.Name, text))
            {
                box.Text = group.Name;
            }
        }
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

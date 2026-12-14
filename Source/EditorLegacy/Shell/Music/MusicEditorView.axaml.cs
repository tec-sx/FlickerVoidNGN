using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Controls.Timelines;
using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>
/// The arrangement editor on the timeline kit: the transport, the cue bar, the ruler and the lanes beside the layers' headers, and
/// the dock under them; it runs the preview's clock while shown. Space plays and pauses, the number keys trigger the cues while the
/// lanes or the ruler have focus, and sounds dropped on a lane become clips, on a fills lane fills, on the row that adds a layer
/// new layers. A double click on a layer's free bars makes an empty clip, and the right button opens the lanes' menu.
/// </summary>
public partial class MusicEditorView : UserControl, IArrangementPrompts
{
    private const double ZoomSteps = 1;

    /// <summary>How far left of a clip's triangle its list starts, and how far under it.</summary>
    private const double ChoicesInset = 6;

    private const double ChoicesGap = 3;

    /// <summary>How far a header is dragged up or down before it moves its layer, so a click still picks it.</summary>
    private const double HeaderDragStart = 5;

    private static readonly Cursor HeaderDragCursor = new(StandardCursorType.SizeNorthSouth);

    private LaneHeader? _pressedHeader;
    private Point _pressedAt;
    private bool _dragsLayer;

    public MusicEditorView()
    {
        InitializeComponent();
        UndoShortcuts.Attach(this, () => History);
        KeyDown += HandleKeyDown;
        Lanes.AddHandler(KeyDownEvent, HandleTimelineKey, RoutingStrategies.Tunnel);
        Ruler.AddHandler(KeyDownEvent, HandleTimelineKey, RoutingStrategies.Tunnel);
        Lanes.AddHandler(DragDrop.DragOverEvent, HandleDragOver);
        Lanes.AddHandler(DragDrop.DropEvent, HandleDrop);
        Lanes.ChoicesRequested += ShowChoices;
        Lanes.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width > 0)
            {
                Editor?.FitOnce();
            }
        };
        Lanes.ChoicesStepped += (item, step) => Editor?.StepChoices(item, step);
        Lanes.EmptyDoubleClicked += (lane, time) => Editor?.AddEmptyClip(lane, time);
        Lanes.MenuRequested += ShowLaneMenu;
        LaneHeaders.AddHandler(PointerPressedEvent, HandleHeaderPressed);
        LaneHeaders.AddHandler(PointerMovedEvent, HandleHeaderMoved);
        LaneHeaders.AddHandler(PointerReleasedEvent, HandleHeaderReleased);
        LaneHeaders.AddHandler(PointerCaptureLostEvent, (_, _) => EndHeaderDrag());
        LanesScroll.AddHandler(PointerWheelChangedEvent, HandleLanesWheel, RoutingStrategies.Tunnel);
    }

    /// <summary>The list of a clip's sounds while its triangle has it open.</summary>
    public ClipChoicesView? ShownChoices { get; private set; }

    /// <summary>The lanes' menu while a right click has it open.</summary>
    public MenuFlyout? ShownMenu { get; private set; }

    /// <summary>The arrangement file's undo and redo steps, which Ctrl+Z and Ctrl+Y here step through.</summary>
    public UndoHistory? History { get; set; }

    private MusicEditorViewModel? Editor => DataContext as MusicEditorViewModel;

    /// <summary>Asks whether a cue's clips go with it, as the edits ask before deleting a cue that holds clips.</summary>
    public Task<CueDeleteChoice> AskDeleteCue(string cue, int clips)
    {
        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top is not Window window)
        {
            return Task.FromResult(CueDeleteChoice.KeepClips);
        }

        return CueDeletePrompt.Ask(window, cue, clips);
    }

    /// <summary>Asks before a change of sound groups that reaches past what was picked.</summary>
    public Task<bool> Confirm(string question, string detail, string yes, string no = "Cancel")
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            return Task.FromResult(false);
        }

        return ConfirmPrompt.Ask(window, question, detail, yes, no);
    }

    /// <summary>Asks for a name, such as a new sound group's.</summary>
    public Task<string?> AskName(string question, string name)
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            return Task.FromResult<string?>(null);
        }

        return NamePrompt.Ask(window, question, name);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Editor is { } editor)
        {
            editor.Prompts = this;
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Space && Editor is { } editor && args.Source is not TextBox)
        {
            editor.Transport.TogglePlay();
            args.Handled = true;
        }
    }

    /// <summary>The number keys trigger the cues, only while the lanes or the ruler have focus, never while typing in a field.</summary>
    private void HandleTimelineKey(object? sender, KeyEventArgs args)
    {
        if (Editor is not { } editor || args.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        int number = args.Key switch
        {
            >= Key.D1 and <= Key.D9 => args.Key - Key.D0,
            >= Key.NumPad1 and <= Key.NumPad9 => args.Key - Key.NumPad0,
            _ => 0,
        };
        if (number > 0 && editor.PressKey(number))
        {
            args.Handled = true;
        }
    }

    private void HandleHeaderTapped(object? sender, TappedEventArgs args) => Pick(sender);

    private void HandleToggleCollapsed(object? sender, RoutedEventArgs args)
    {
        if (sender is StyledElement { DataContext: MusicLaneRow row } && Editor is { } editor)
        {
            editor.ToggleCollapsed(row);
        }
    }

    private void HandleRemoveShotLayer(object? sender, RoutedEventArgs args) => Pick(sender)?.RemoveShotLayerCommand.Execute(null);

    private void HandleTriggerShot(object? sender, RoutedEventArgs args) => Pick(sender)?.TriggerShotCommand.Execute(null);

    private void HandleMoveLayerUp(object? sender, RoutedEventArgs args) => Pick(sender)?.MoveUpCommand.Execute(null);

    private void HandleMoveLayerDown(object? sender, RoutedEventArgs args) => Pick(sender)?.MoveDownCommand.Execute(null);

    private void HandleRemoveLayer(object? sender, RoutedEventArgs args) => Pick(sender)?.RemoveLayerCommand.Execute(null);

    /// <summary>Ctrl with the wheel over the lanes or the headers makes the layers' rows taller or shorter.</summary>
    private void HandleLanesWheel(object? sender, PointerWheelEventArgs args)
    {
        if (Editor is not { } editor || !args.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        double notches = TimelineInput.Notches(args.Delta);
        editor.ScaleLanes(notches);
        args.Handled = true;
    }

    /// <summary>A layer's header pressed where no button or field took the press may be dragged up or down to move the layer.</summary>
    private void HandleHeaderPressed(object? sender, PointerPressedEventArgs args)
    {
        PointerPoint point = args.GetCurrentPoint(LaneHeaders);
        if (!point.Properties.IsLeftButtonPressed || args.Source is not Visual source)
        {
            return;
        }

        LaneHeader? header = source.FindAncestorOfType<LaneHeader>(includeSelf: true);
        if (header?.DataContext is not MusicLaneRow { Layer: not null, IsSub: false })
        {
            return;
        }

        _pressedHeader = header;
        _pressedAt = point.Position;
    }

    private void HandleHeaderMoved(object? sender, PointerEventArgs args)
    {
        if (_pressedHeader?.DataContext is not MusicLaneRow { Layer: { } layer } || Editor is not { } editor)
        {
            return;
        }

        Point at = args.GetPosition(LaneHeaders);
        if (!_dragsLayer)
        {
            if (Math.Abs(at.Y - _pressedAt.Y) < HeaderDragStart)
            {
                return;
            }

            _dragsLayer = true;
            args.Pointer.Capture(LaneHeaders);
            _pressedHeader.Opacity = 0.5;
            LaneHeaders.Cursor = HeaderDragCursor;
        }

        LayerDrop drop = editor.FindLayerDrop(layer, at.Y);
        LayerDropLine.Width = LanesGrid.Bounds.Width;
        Canvas.SetTop(LayerDropLine, drop.Line - (LayerDropLine.Height / 2));
        LayerDropLine.IsVisible = true;
        args.Handled = true;
    }

    private void HandleHeaderReleased(object? sender, PointerReleasedEventArgs args)
    {
        if (_dragsLayer && _pressedHeader?.DataContext is MusicLaneRow { Layer: { } layer } && Editor is { } editor)
        {
            Point at = args.GetPosition(LaneHeaders);
            LayerDrop drop = editor.FindLayerDrop(layer, at.Y);
            EndHeaderDrag();
            args.Pointer.Capture(null);
            editor.MoveLayerTo(layer, drop.Target);
            args.Handled = true;
            return;
        }

        EndHeaderDrag();
    }

    private void EndHeaderDrag()
    {
        if (_pressedHeader is { } header)
        {
            header.Opacity = 1;
        }

        _pressedHeader = null;
        _dragsLayer = false;
        LayerDropLine.IsVisible = false;
        LaneHeaders.Cursor = null;
    }

    /// <summary>Picks the layer of a header clicked or opened; the lanes take the keys after.</summary>
    private MusicEditorViewModel? Pick(object? sender)
    {
        if (sender is not StyledElement { DataContext: MusicLaneRow row } || Editor is not { } editor)
        {
            return null;
        }

        if (row.Shot is { } shot)
        {
            editor.SelectShot(shot);
        }
        else if (row.Layer is { } layer)
        {
            editor.SelectLayer(layer);
        }

        Lanes.Focus();
        return editor;
    }

    private void HandleZoomIn(object? sender, RoutedEventArgs args) => Zoom(ZoomSteps);

    private void HandleZoomOut(object? sender, RoutedEventArgs args) => Zoom(-ZoomSteps);

    private void Zoom(double steps)
    {
        if (Editor is { } editor)
        {
            TimeRange range = editor.Timeline.Range;
            range.ZoomAt(range.Width / 2, steps);
        }
    }

    private void HandleFit(object? sender, RoutedEventArgs args) => Editor?.Timeline.Fit();

    /// <summary>Opens the list of a clip's sounds under its triangle.</summary>
    private void ShowChoices(TimelineItem item, Rect triangle)
    {
        if (Editor?.OpenChoices(item) is not { } choices)
        {
            return;
        }

        ClipChoicesView view = new() { DataContext = choices, Audition = Editor.Audition };
        Flyout flyout = new()
        {
            Content = view,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.BottomRight,
            HorizontalOffset = triangle.Left - ChoicesInset,
            VerticalOffset = triangle.Bottom + ChoicesGap,
            FlyoutPresenterClasses = { "bare" },
        };
        view.Picked += () => flyout.Hide();
        view.SetGroupRequested += () =>
        {
            flyout.Hide();
            Editor?.ShowGroupOf(choices.Layer);
        };
        flyout.Closed += (_, _) => ShownChoices = null;
        ShownChoices = view;
        flyout.ShowAt(Lanes);
    }

    /// <summary>
    /// Opens the lanes' menu at the pointer: an empty clip on a layer's free bars, then removing the sections picked (X, Delete) or
    /// the whole loops they are in (Ctrl+X, Ctrl+Delete), as the editor describes them for what is picked.
    /// </summary>
    private void ShowLaneMenu(TimelineHit hit, double time)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        LaneMenu described = editor.DescribeMenu(hit.Row?.Lane, hit.Item is not null, time);
        MenuFlyout menu = new();
        if (described.AddTo is not null && hit.Row?.Lane is { } lane)
        {
            MenuItem add = MakeItem(described.AddText, LucideIcons.Add, null);
            add.Click += (_, _) => editor.AddEmptyClip(lane, described.Time);
            menu.Items.Add(add);
        }

        if (described.Remove is { } remove)
        {
            KeyGesture single = new(Key.X);
            MenuItem item = MakeItem(remove, LucideIcons.Delete, single);
            item.Click += (_, _) => TimelineEdit.DeleteSelected(editor.Timeline);
            menu.Items.Add(item);
        }

        if (described.RemoveWhole is { } whole)
        {
            KeyGesture all = new(Key.X, KeyModifiers.Control);
            MenuItem item = MakeItem(whole, LucideIcons.Delete, all);
            item.Classes.Add("warning");
            item.Click += (_, _) => TimelineEdit.DeleteSelected(editor.Timeline, whole: true);
            menu.Items.Add(item);
        }

        if (menu.Items.Count == 0)
        {
            return;
        }

        menu.Closed += (_, _) => ShownMenu = null;
        ShownMenu = menu;
        menu.ShowAt(Lanes, showAtPointer: true);
    }

    private static MenuItem MakeItem(string header, Avalonia.Media.Geometry icon, KeyGesture? gesture)
    {
        return new MenuItem
        {
            Header = header,
            Icon = new PathIcon { Data = icon },
            InputGesture = gesture,
        };
    }

    /// <summary>Takes a sound over the lanes, but not over a scatter layer's lane, where the pointer shows the drop is refused.</summary>
    private void HandleDragOver(object? sender, DragEventArgs args)
    {
        bool sound = SoundDrag.GetPath(args.DataTransfer) is not null || SoundDrag.GetFiles(args.DataTransfer).Count > 0;
        if (sound && Editor is { } editor)
        {
            Point at = args.GetPosition(Lanes);
            TimelineLane? lane = FindLane(editor.Timeline, at.Y);
            sound = editor.TakesSounds(lane);
        }

        args.DragEffects = sound ? DragDropEffects.Copy : DragDropEffects.None;
        args.Handled = true;
    }

    /// <summary>Drops a sound where it fell: the lane under the pointer and the time at it.</summary>
    private void HandleDrop(object? sender, DragEventArgs args)
    {
        if (Editor is not { } editor)
        {
            return;
        }

        Point at = args.GetPosition(Lanes);
        TimelineLane? lane = FindLane(editor.Timeline, at.Y);
        double time = editor.Timeline.Range.ToTime(at.X);
        string? path = SoundDrag.GetPath(args.DataTransfer);
        if (path is not null)
        {
            _ = editor.DropSound(path, lane, time);
            args.Handled = true;
            return;
        }

        IReadOnlyList<string> files = SoundDrag.GetFiles(args.DataTransfer);
        if (files.Count > 0)
        {
            _ = editor.ImportAndDrop(files, lane, time);
            args.Handled = true;
        }
    }

    private static TimelineLane? FindLane(TimelineViewModel timeline, double y)
    {
        foreach (TimelineRow row in timeline.GetRows())
        {
            if (y >= row.Top && y < row.Bottom)
            {
                return row.Lane;
            }
        }

        return null;
    }
}

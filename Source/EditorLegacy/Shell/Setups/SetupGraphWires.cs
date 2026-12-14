using System.Collections.Specialized;
using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// Draws the Pose graph view's wires from output to pin: poses solid and values dashed, bright where the pose or value flowed on the
/// frame shown live and dim where it did not, the selected one in the accent; the wire being dragged; and the dotted line from the
/// wire a pose is pinned on down to its card.
/// </summary>
public sealed class SetupGraphWires : Control
{
    public static readonly StyledProperty<SetupGraphViewModel?> GraphProperty =
        AvaloniaProperty.Register<SetupGraphWires, SetupGraphViewModel?>(nameof(Graph));

    private static readonly IBrush PoseBrush = new SolidColorBrush(Color.Parse("#6FB98A"));
    private static readonly IBrush ValueBrush = new SolidColorBrush(Color.Parse("#7FA9CC"));
    private static readonly IBrush DimBrush = new SolidColorBrush(Color.Parse("#4A3D31"));
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#F5A639"));
    private static readonly DashStyle ValueDash = new([3, 3], 0);
    private static readonly Pen PosePen = new(PoseBrush, 1.75);
    private static readonly Pen LitPosePen = new(PoseBrush, 2.25);
    private static readonly Pen ValuePen = new(ValueBrush, 1.5) { DashStyle = ValueDash };
    private static readonly Pen DimPen = new(DimBrush, 1.5);
    private static readonly Pen DimValuePen = new(DimBrush, 1.5) { DashStyle = ValueDash };
    private static readonly Pen SelectedPen = new(AccentBrush, 2.25);
    private static readonly Pen PendingPen = new(AccentBrush, 2);
    private static readonly Pen WatchPen = new(new SolidColorBrush(Color.Parse("#8F8372")), 1) { DashStyle = new DashStyle([2, 3], 0) };

    private SetupGraphViewModel? _watched;
    private SetupWatchedPose? _card;
    private (Point Start, Point End)? _pending;

    static SetupGraphWires()
    {
        AffectsRender<SetupGraphWires>(GraphProperty);
    }

    public SetupGraphViewModel? Graph
    {
        get => GetValue(GraphProperty);
        set => SetValue(GraphProperty, value);
    }

    /// <summary>Shows the wire being dragged from <paramref name="start"/>, or none.</summary>
    public void SetPending(Point? start, Point end)
    {
        _pending = start is { } from ? (from, end) : null;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (Graph is { } graph)
        {
            bool live = graph.IsLive;
            foreach (SetupGraphWire wire in graph.Wires)
            {
                Pen pen = SelectPen(wire, live);
                DrawWire(context, pen, ToPoint(wire.Start), ToPoint(wire.End));
            }

            if (graph.Watched is { } watched)
            {
                DrawWatched(context, watched);
            }
        }

        if (_pending is { } pending)
        {
            DrawWire(context, PendingPen, pending.Start, pending.End);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GraphProperty)
        {
            Watch(Graph);
        }
    }

    private static Point ToPoint(FlowPoint point) => new(point.X, point.Y);

    private static Pen SelectPen(SetupGraphWire wire, bool live)
    {
        if (wire.IsSelected)
        {
            return SelectedPen;
        }

        bool pose = wire.Kind == PinKind.Pose;
        if (live && !wire.IsLit)
        {
            return pose ? DimPen : DimValuePen;
        }

        if (!pose)
        {
            return ValuePen;
        }

        return wire.IsLit ? LitPosePen : PosePen;
    }

    private static void DrawWire(DrawingContext context, Pen pen, Point start, Point end)
    {
        FlowPoint from = new(start.X, start.Y);
        FlowPoint to = new(end.X, end.Y);
        IReadOnlyList<SetupWireSegment> segments = SetupWireSegment.Between(from, to);
        StreamGeometry geometry = new();
        using (StreamGeometryContext figure = geometry.Open())
        {
            figure.BeginFigure(start, false);
            foreach (SetupWireSegment segment in segments)
            {
                figure.CubicBezierTo(ToPoint(segment.First), ToPoint(segment.Second), ToPoint(segment.End));
            }

            figure.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>A dot on the wire and a dotted line from it to the nearest point of the card's top.</summary>
    private static void DrawWatched(DrawingContext context, SetupWatchedPose watched)
    {
        Point anchor = ToPoint(watched.Anchor);
        double x = Math.Clamp(anchor.X, watched.X + 12, watched.X + SetupWatchedPose.Width - 12);
        double y = anchor.Y < watched.Y ? watched.Y : watched.Y + SetupWatchedPose.Height;
        context.DrawLine(WatchPen, anchor, new Point(x, y));
        context.DrawEllipse(PoseBrush, null, anchor, 3.5, 3.5);
    }

    private void Watch(SetupGraphViewModel? graph)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= HandleGraphChanged;
            _watched.Wires.CollectionChanged -= HandleWiresChanged;
            foreach (SetupGraphWire wire in _watched.Wires)
            {
                wire.PropertyChanged -= HandleChanged;
            }
        }

        WatchCard(null);
        _watched = graph;
        if (graph is null)
        {
            return;
        }

        graph.PropertyChanged += HandleGraphChanged;
        graph.Wires.CollectionChanged += HandleWiresChanged;
        foreach (SetupGraphWire wire in graph.Wires)
        {
            wire.PropertyChanged += HandleChanged;
        }

        WatchCard(graph.Watched);
    }

    private void WatchCard(SetupWatchedPose? card)
    {
        if (_card is not null)
        {
            _card.PropertyChanged -= HandleChanged;
        }

        _card = card;
        if (card is not null)
        {
            card.PropertyChanged += HandleChanged;
        }
    }

    private void HandleWiresChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (SetupGraphWire wire in e.OldItems?.OfType<SetupGraphWire>() ?? [])
        {
            wire.PropertyChanged -= HandleChanged;
        }

        foreach (SetupGraphWire wire in e.NewItems?.OfType<SetupGraphWire>() ?? [])
        {
            wire.PropertyChanged += HandleChanged;
        }

        InvalidateVisual();
    }

    private void HandleGraphChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupGraphViewModel.Watched))
        {
            WatchCard(_watched?.Watched);
        }

        InvalidateVisual();
    }

    private void HandleChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}

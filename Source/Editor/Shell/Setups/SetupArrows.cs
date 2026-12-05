using System.Collections.Specialized;
using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.Editor.Core.Flows;
using FlickerVoid.Editor.Core.Setups;

namespace FlickerVoid.Editor.Setups;

/// <summary>
/// Draws a machine's transitions as curves with heads where they enter, the selected one in the accent and the one the live
/// character crosses in green, the entry's dot and arrow into the state the machine starts in, and the arrow being dragged.
/// </summary>
public sealed class SetupArrows : Control
{
    public static readonly StyledProperty<SetupStatesViewModel?> StatesProperty =
        AvaloniaProperty.Register<SetupArrows, SetupStatesViewModel?>(nameof(States));

    /// <summary>How far left of the entry state its dot stands, in canvas units.</summary>
    public const double EntryReach = 90;

    private const double HeadLength = 9;
    private const double HeadWidth = 4.5;

    private static readonly IBrush WireBrush = new SolidColorBrush(Color.Parse("#8F8372"));
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#F5A639"));
    private static readonly IBrush LiveBrush = new SolidColorBrush(Color.Parse("#A6C33F"));
    private static readonly IBrush EntryBrush = new SolidColorBrush(Color.Parse("#B6AB99"));
    private static readonly Pen WirePen = new(WireBrush, 1.5);
    private static readonly Pen SelectedPen = new(AccentBrush, 2.25);
    private static readonly Pen LivePen = new(LiveBrush, 2.25);
    private static readonly Pen EntryPen = new(EntryBrush, 1.5);
    private static readonly Pen PendingPen = new(AccentBrush, 2) { DashStyle = new DashStyle([4, 4], 0) };

    private SetupStatesViewModel? _watched;
    private (Point Start, Point End)? _pending;

    static SetupArrows()
    {
        AffectsRender<SetupArrows>(StatesProperty);
    }

    public SetupStatesViewModel? States
    {
        get => GetValue(StatesProperty);
        set => SetValue(StatesProperty, value);
    }

    /// <summary>Shows the transition being dragged from a state, or none.</summary>
    public void SetPending(Point? start, Point end)
    {
        _pending = start is { } from ? (from, end) : null;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (States is not { } states)
        {
            return;
        }

        foreach (SetupArrow arrow in states.Arrows)
        {
            Pen pen = WirePen;
            if (arrow.IsLive)
            {
                pen = LivePen;
            }

            if (arrow.IsSelected)
            {
                pen = SelectedPen;
            }

            DrawCurve(context, pen, arrow);
        }

        if (states.States.FirstOrDefault(static state => state.IsEntry) is { } entry)
        {
            Point end = new(entry.X, entry.CenterY);
            Point dot = new(entry.X - EntryReach, entry.CenterY);
            context.DrawEllipse(EntryBrush, null, dot, 7, 7);
            context.DrawLine(EntryPen, new Point(dot.X + 7, dot.Y), end);
            DrawHead(context, EntryBrush, end, new Vector(1, 0));
        }

        if (_pending is { } pending)
        {
            context.DrawLine(PendingPen, pending.Start, pending.End);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StatesProperty)
        {
            Watch(States);
        }
    }

    private static void DrawCurve(DrawingContext context, Pen pen, SetupArrow arrow)
    {
        Point start = ToPoint(arrow.Start);
        Point end = ToPoint(arrow.End);
        Point first = ToPoint(arrow.FirstControl);
        Point second = ToPoint(arrow.SecondControl);
        StreamGeometry geometry = new();
        using (StreamGeometryContext figure = geometry.Open())
        {
            figure.BeginFigure(start, false);
            figure.CubicBezierTo(first, second, end);
            figure.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);
        Vector direction = end - second;
        if (direction.Length < 0.001)
        {
            direction = end - start;
        }

        DrawHead(context, pen.Brush, end, direction);
    }

    private static void DrawHead(DrawingContext context, IBrush? brush, Point tip, Vector direction)
    {
        double length = direction.Length;
        if (length < 0.001)
        {
            return;
        }

        Vector along = direction / length;
        Vector across = new(-along.Y, along.X);
        Point back = tip - (along * HeadLength);
        StreamGeometry head = new();
        using (StreamGeometryContext figure = head.Open())
        {
            figure.BeginFigure(tip, true);
            figure.LineTo(back + (across * HeadWidth));
            figure.LineTo(back - (across * HeadWidth));
            figure.EndFigure(true);
        }

        context.DrawGeometry(brush, null, head);
    }

    private static Point ToPoint(FlowPoint point) => new(point.X, point.Y);

    private void Watch(SetupStatesViewModel? states)
    {
        if (_watched is not null)
        {
            _watched.Arrows.CollectionChanged -= HandleChanged;
            _watched.States.CollectionChanged -= HandleChanged;
            _watched.PropertyChanged -= HandlePropertyChanged;
        }

        _watched = states;
        if (states is not null)
        {
            states.Arrows.CollectionChanged += HandleChanged;
            states.States.CollectionChanged += HandleChanged;
            states.PropertyChanged += HandlePropertyChanged;
        }

        InvalidateVisual();
    }

    private void HandleChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void HandlePropertyChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}

using System.Collections.Specialized;
using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Setups;

namespace FlickerVoid.EditorLegacy.Setups;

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

        IBrush wire = ThemeColors.Brush(this, "EditorHintBrush");
        IBrush accent = ThemeColors.Brush(this, "EditorAccentBrush");
        IBrush entryBrush = ThemeColors.Brush(this, "EditorMutedTextBrush");
        Pen wirePen = new(wire, 1.5);
        Pen selectedPen = new(accent, 2.25);
        IBrush live = ThemeColors.Brush(this, "EditorPlayBrush");
        Pen livePen = new(live, 2.25);
        Pen entryPen = new(entryBrush, 1.5);
        Pen pendingPen = new(accent, 2) { DashStyle = new DashStyle([4, 4], 0) };
        foreach (SetupArrow arrow in states.Arrows)
        {
            Pen pen = wirePen;
            if (arrow.IsLive)
            {
                pen = livePen;
            }

            if (arrow.IsSelected)
            {
                pen = selectedPen;
            }

            DrawCurve(context, pen, arrow);
        }

        if (states.States.FirstOrDefault(static state => state.IsEntry) is { } entry)
        {
            Point end = new(entry.X, entry.CenterY);
            Point dot = new(entry.X - EntryReach, entry.CenterY);
            context.DrawEllipse(entryBrush, null, dot, 7, 7);
            context.DrawLine(entryPen, new Point(dot.X + 7, dot.Y), end);
            DrawHead(context, entryBrush, end, new Vector(1, 0));
        }

        if (_pending is { } pending)
        {
            context.DrawLine(pendingPen, pending.Start, pending.End);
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

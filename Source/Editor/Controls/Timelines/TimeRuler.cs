using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Controls.Timelines;

/// <summary>
/// The time ruler of every timeline (rule R28): its scale's ticks and labels (section starts bright), the shade outside a day,
/// the regions' tabs, and the position line with its chip. Pressing scrubs the cursor, a drag along empty ruler draws a region
/// where the timeline allows it, a drag on a tab moves its region and on its edges resizes it; the wheel zooms about the pointer
/// and Shift with the wheel pans, the middle button drags the view. Holding Alt turns snapping off. Given the seconds a unit of
/// time lasts (a bar's), a strip of seconds over it holds the position's handle, which a press or a drag anywhere on it moves.
/// </summary>
public sealed class TimeRuler : TimelineControl
{
    public const double DefaultHeight = 24;

    /// <summary>The height of the strip of seconds over the ruler, where the position's handle is.</summary>
    public const double SecondsHeight = 16;

    /// <summary>The handle's half width: a tab as wide as a finger's tip, pointing down at the position line.</summary>
    private const double HandleHalf = 5;

    /// <summary>Where a label and its tick start from the ruler's top.</summary>
    public const double LabelTop = 5;

    /// <summary>Where the position chip sits from the ruler's top.</summary>
    public const double ChipTop = 4;

    public static readonly StyledProperty<bool> ShowsRegionsProperty = AvaloniaProperty.Register<TimeRuler, bool>(nameof(ShowsRegions), true);

    public static readonly StyledProperty<bool> ShowsPositionProperty = AvaloniaProperty.Register<TimeRuler, bool>(nameof(ShowsPosition), true);

    /// <summary>The seconds one unit of the timeline's time lasts, which shows the strip of seconds; 0 for none.</summary>
    public static readonly StyledProperty<double> SecondsPerUnitProperty = AvaloniaProperty.Register<TimeRuler, double>(nameof(SecondsPerUnit));

    /// <summary>How many tick labels are kept before they are all laid out again.</summary>
    private const int MaxLabels = 256;

    private readonly List<TimeTick> _ticks = [];
    private readonly List<TimeTick> _secondTicks = [];
    private readonly TimeRange _seconds = new();
    private readonly SecondScale _secondScale = new();
    private readonly Cursor _hand = new(StandardCursorType.Hand);

    // Tick labels repeat from frame to frame while the view holds still, so each is laid out once.
    private readonly Dictionary<(string Text, Color Color, FontWeight Weight), FormattedText> _labels = [];
    private TimelineDrag? _drag;
    private TimelinePan? _pan;

    static TimeRuler()
    {
        AffectsRender<TimeRuler>(ShowsRegionsProperty, ShowsPositionProperty, SecondsPerUnitProperty);
        FocusableProperty.OverrideDefaultValue<TimeRuler>(true);
    }

    public TimeRuler()
    {
        Height = DefaultHeight;
        ClipToBounds = true;
    }

    public bool ShowsRegions
    {
        get => GetValue(ShowsRegionsProperty);
        set => SetValue(ShowsRegionsProperty, value);
    }

    public bool ShowsPosition
    {
        get => GetValue(ShowsPositionProperty);
        set => SetValue(ShowsPositionProperty, value);
    }

    public double SecondsPerUnit
    {
        get => GetValue(SecondsPerUnitProperty);
        set => SetValue(SecondsPerUnitProperty, value);
    }

    /// <summary>The height of the strip of seconds, or 0 without it.</summary>
    private double StripHeight => SecondsPerUnit > 0 ? SecondsHeight : 0;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SecondsPerUnitProperty)
        {
            Height = DefaultHeight + StripHeight;
        }
    }

    protected override bool DrawsPosition => true;

    protected override void Draw(DrawingContext context)
    {
        double strip = StripHeight;
        StyledColors colors = StyledColors.Read(this);
        context.DrawRectangle(TimelineDrawing.Brush(colors.Base), null, new Rect(Bounds.Size));
        if (Timeline is not { } timeline)
        {
            return;
        }

        if (strip > 0)
        {
            DrawSeconds(context, timeline, colors);
        }

        Rect bounds = new(0, 0, Bounds.Width, Math.Max(Bounds.Height - strip, 0));
        using DrawingContext.PushedState below = context.PushTransform(Matrix.CreateTranslation(0, strip));

        TimelineDrawing.ShadeOutsidePeriod(context, timeline, bounds, ThemeColors.Fade(colors.Deep, 0.6));
        double time = TimelineDrawing.PositionOf(timeline);
        double x = timeline.Range.ToX(time);
        // A strip in the ruler's own unit tells the time already.
        bool showChip = ShowsPosition && SecondsPerUnit != 1 && x >= 0 && x <= bounds.Width;
        double left = showChip ? TimelineDrawing.ChipLeft(x, bounds.Width) : double.NegativeInfinity;
        DrawTicks(context, timeline, bounds, colors, left);
        if (ShowsRegions)
        {
            DrawLead(context, timeline, bounds, colors);
            DrawTabs(context, timeline, bounds, colors);
        }

        TimelineDrawing.HorizontalLine(context, colors.Line, bounds.Height - 1, 0, bounds.Width);
        if (!showChip)
        {
            return;
        }

        string label = timeline.Scale.Format(time);
        TimelineDrawing.Position(context, x, bounds.Height, ChipTop, label, colors.Accent, colors.AccentInk, bounds.Width);
    }

    /// <summary>Writes the timeline's lead label over the time before its first region, in place of the bar numbers there.</summary>
    private static void DrawLead(DrawingContext context, TimelineViewModel timeline, Rect bounds, StyledColors colors)
    {
        if (timeline.LeadLabel is not { } label || timeline.Regions.Count == 0)
        {
            return;
        }

        double first = timeline.Regions.Min(region => region.Start);
        double left = Math.Max(timeline.Range.ToX(0), 0);
        double right = Math.Min(timeline.Range.ToX(first), bounds.Width);
        if (first <= 0 || right - left < 24)
        {
            return;
        }

        Rect lead = new(left, 0, right - left, bounds.Height - 1);
        context.DrawRectangle(TimelineDrawing.Brush(colors.Base), null, lead);
        FormattedText text = TimelineDrawing.Text(label, 10.5, colors.MutedText);
        double top = (bounds.Height - text.Height) / 2;
        context.DrawText(text, new Point(left + 8, top));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Timeline is not { } timeline)
        {
            return;
        }

        _pan = TimelinePan.Press(this, e);
        if (_pan is not null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        Point position = e.GetPosition(this);
        double x = position.X;
        if (position.Y < StripHeight)
        {
            bool snapped = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
            _drag = TimelineEdit.PressScrub(timeline, x, snapped);
            e.Pointer.Capture(this);
            Focus();
            e.Handled = true;
            return;
        }

        TimelineHit hit = TimelineEdit.HitRuler(timeline, x);
        if (!ShowsRegions)
        {
            hit = new TimelineHit(TimelineHitKind.Ruler, null, null, null);
        }

        bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        _drag = TimelineEdit.Press(timeline, hit, x, snap, add: false);
        e.Pointer.Capture(this);
        Focus();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_pan is not null && Timeline is { } timeline)
        {
            _pan.Move(timeline, e);
            return;
        }

        if (_drag is null)
        {
            bool onStrip = e.GetPosition(this).Y < StripHeight;
            Cursor = onStrip ? _hand : Cursor.Default;
            return;
        }

        bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        _drag.Move(e.GetPosition(this).X, snap);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _pan = null;
        _drag?.Release();
        _drag = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Timeline is not { } timeline)
        {
            return;
        }

        TimelineInput.Wheel(timeline, e, e.GetPosition(this).X);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Timeline is { } timeline)
        {
            TimelineInput.Keys(timeline, e);
        }
    }

    /// <summary>
    /// The strip of seconds over the ruler: round seconds labelled with lines between, laid out by a range in seconds that follows
    /// the timeline's, and the position's handle, a tab pointing down at the position line.
    /// </summary>
    private void DrawSeconds(DrawingContext context, TimelineViewModel timeline, StyledColors colors)
    {
        double width = Bounds.Width;
        Rect strip = new(0, 0, width, SecondsHeight);
        context.DrawRectangle(TimelineDrawing.Brush(colors.Deep), null, strip);
        double perUnit = SecondsPerUnit;
        _seconds.Resize(width);
        _seconds.Show(timeline.Range.MinTime * perUnit, timeline.Range.MaxTime * perUnit);
        _secondScale.GetTicks(_seconds, _secondTicks);
        foreach (TimeTick tick in _secondTicks)
        {
            double x = _seconds.ToX(tick.Time);
            if (tick.Label is null)
            {
                TimelineDrawing.VerticalLine(context, colors.Line, x, SecondsHeight - 3, SecondsHeight);
                continue;
            }

            TimelineDrawing.VerticalLine(context, colors.Line, x, 2, SecondsHeight);
            FormattedText label = GetLabel(tick.Label, colors.Hint, FontWeight.Normal);
            double top = (SecondsHeight - label.Height) / 2;
            context.DrawText(label, new Point(TimelineDrawing.Crisp(x) + 3, top));
        }

        TimelineDrawing.HorizontalLine(context, colors.Line, SecondsHeight - 1, 0, width);
        if (!ShowsPosition)
        {
            return;
        }

        double time = TimelineDrawing.PositionOf(timeline);
        double position = timeline.Range.ToX(time);
        double at = TimelineDrawing.Crisp(position);
        StreamGeometry handle = new();
        using (StreamGeometryContext shape = handle.Open())
        {
            shape.BeginFigure(new Point(at - HandleHalf, 1), true);
            shape.LineTo(new Point(at + HandleHalf, 1));
            shape.LineTo(new Point(at + HandleHalf, SecondsHeight - 7));
            shape.LineTo(new Point(at, SecondsHeight));
            shape.LineTo(new Point(at - HandleHalf, SecondsHeight - 7));
            shape.EndFigure(true);
        }

        context.DrawGeometry(TimelineDrawing.Brush(colors.Accent), null, handle);
    }

    private void DrawTicks(DrawingContext context, TimelineViewModel timeline, Rect bounds, StyledColors colors, double chipLeft)
    {
        timeline.Scale.GetTicks(timeline.Range, _ticks);
        foreach (TimeTick tick in _ticks)
        {
            double x = timeline.Range.ToX(tick.Time);
            if (tick.Label is null)
            {
                double length = 6;
                if (tick.Level == TickLevel.Minor)
                {
                    length = 4;
                }

                TimelineDrawing.VerticalLine(context, colors.Line, x, bounds.Height - length, bounds.Height);
                continue;
            }

            bool section = tick.Level == TickLevel.Section;
            Color line = colors.Line;
            Color text = colors.Hint;
            FontWeight weight = FontWeight.Normal;
            if (section)
            {
                line = colors.Hint;
                text = colors.Text;
                weight = FontWeight.SemiBold;
            }

            TimelineDrawing.VerticalLine(context, line, x, LabelTop, bounds.Height);
            FormattedText label = GetLabel(tick.Label, text, weight);
            double left = TimelineDrawing.Crisp(x) + 4;
            if (left + label.Width <= chipLeft - 2 || left >= chipLeft + TimelineDrawing.ChipWidth + 2)
            {
                Point origin = new Point(left, LabelTop - 1);
                context.DrawText(label, origin);
            }
        }
    }

    private void DrawTabs(DrawingContext context, TimelineViewModel timeline, Rect bounds, StyledColors colors)
    {
        foreach (TimelineRegion region in timeline.Regions)
        {
            Rect tab = GetSpan(timeline, region.Start, region.End, bounds);
            if (tab.Width <= 0)
            {
                continue;
            }

            Color tint = ThemeColors.Find(this, region.Tint);
            StyledColors tinted = colors.WithTint(tint);
            RegionDrawing.DrawTab(context, region, tab, timeline.Scale.Unit, tinted);
        }

        if (timeline.Draft is { } draft)
        {
            Rect span = GetSpan(timeline, draft.Start, draft.End, bounds);
            RegionDrawing.DrawDraft(context, span, colors.Accent);
        }
    }

    private FormattedText GetLabel(string text, Color color, FontWeight weight)
    {
        (string, Color, FontWeight) key = (text, color, weight);
        if (_labels.TryGetValue(key, out FormattedText? kept))
        {
            return kept;
        }

        if (_labels.Count >= MaxLabels)
        {
            _labels.Clear();
        }

        FormattedText label = TimelineDrawing.Text(text, 10.5, color, weight);
        _labels.Add(key, label);
        return label;
    }

    private static Rect GetSpan(TimelineViewModel timeline, double start, double end, Rect bounds)
    {
        double left = Math.Round(timeline.Range.ToX(start));
        double right = Math.Round(timeline.Range.ToX(end));
        return new Rect(left, 0, Math.Max(right - left, 0), bounds.Height);
    }
}

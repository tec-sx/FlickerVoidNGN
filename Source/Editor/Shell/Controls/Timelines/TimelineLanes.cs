using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

using FlickerVoid.Editor.Core.Timelines;

namespace FlickerVoid.Editor.Controls.Timelines;

/// <summary>
/// The lanes of every timeline (rule R28): one row for each lane and the lanes under it, its grid from the scale, and the items
/// within the shown span, each drawn by the painter of its kind; nothing off screen costs anything. As tall as its rows, so a
/// scroller around it and the lane headers scrolls both together. A press picks an item (Ctrl adds it), a drag moves or resizes
/// it, a press on empty lane scrubs, a double click there and the right button ask the owner (for a new item and a menu); the
/// middle button drags the view; the arrows nudge, Delete removes, Home and End move the cursor; the wheel zooms the time
/// (<see cref="TimelineInput.Read"/>), Shift with it pans, and Alt turns snapping off.
/// </summary>
public sealed class TimelineLanes : TimelineControl
{
    private readonly List<TimeTick> _ticks = [];
    private readonly Cursor _hand = new(StandardCursorType.Hand);
    private readonly Cursor _resize = new(StandardCursorType.SizeWestEast);
    private TimelineDrag? _drag;
    private TimelinePan? _pan;

    static TimelineLanes()
    {
        FocusableProperty.OverrideDefaultValue<TimelineLanes>(true);
    }

    public TimelineLanes()
    {
        ClipToBounds = true;
    }

    /// <summary>Raised when an item's triangle is clicked, with where the triangle is in the lanes, to open its choices.</summary>
    public event Action<TimelineItem, Rect>? ChoicesRequested;

    /// <summary>Raised when the wheel turns over an item's triangle, with the step: 1 for the next choice, -1 for the one before.</summary>
    public event Action<TimelineItem, int>? ChoicesStepped;

    /// <summary>Raised on a double click on a lane where no item is, with the lane and the time there, to make an item.</summary>
    public event Action<TimelineLane, double>? EmptyDoubleClicked;

    /// <summary>
    /// Raised when the right button presses, after picking the item under it unless it was picked already, with what is there and
    /// its time, to open a menu.
    /// </summary>
    public event Action<TimelineHit, double>? MenuRequested;

    protected override bool NeedsPulse(TimelineViewModel timeline)
    {
        foreach (TimelineRow row in timeline.GetRows())
        {
            foreach (TimelineItem item in row.Lane.Items)
            {
                if (item.IsQueued)
                {
                    return true;
                }
            }
        }

        return false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = Timeline?.ContentHeight ?? 0;
        return new Size(0, height);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        StyledColors colors = StyledColors.Read(this);
        context.DrawRectangle(TimelineDrawing.Brush(colors.Deep), null, bounds);
        if (Timeline is not { } timeline)
        {
            return;
        }

        timeline.Scale.GetTicks(timeline.Range, _ticks);
        double pulse = Pulse;
        foreach (TimelineRow row in timeline.GetRows())
        {
            Rect area = new(0, row.Top, bounds.Width, row.Lane.Height);
            DrawRow(context, timeline, row, area, colors, pulse);
        }

        TimelineDrawing.ShadeOutsidePeriod(context, timeline, bounds, ThemeColors.Fade(colors.Base, 0.6));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Timeline is not { } timeline)
        {
            return;
        }

        _pan = TimelinePan.Press(this, e);
        if (_pan is not null)
        {
            return;
        }

        Point position = e.GetPosition(this);
        TimelineHit hit = TimelineEdit.HitLanes(timeline, position.X, position.Y);
        PointerPointProperties buttons = e.GetCurrentPoint(this).Properties;
        if (buttons.IsRightButtonPressed)
        {
            PressRight(timeline, hit, position);
            e.Handled = true;
            return;
        }

        if (!buttons.IsLeftButtonPressed)
        {
            return;
        }

        if (e.ClickCount == 2 && hit is { Kind: TimelineHitKind.Lane, Row: { } row })
        {
            double time = timeline.Range.ToTime(position.X);
            EmptyDoubleClicked?.Invoke(row.Lane, time);
            e.Handled = true;
            return;
        }

        if (FindChoices(timeline, hit, position) is { } triangle)
        {
            Focus();
            ChoicesRequested?.Invoke(hit.Item!, triangle);
            e.Handled = true;
            return;
        }

        bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        bool add = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        _drag = TimelineEdit.Press(timeline, hit, position.X, snap, add);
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

        Point position = e.GetPosition(this);
        if (_drag is null)
        {
            UpdateCursor(position);
            return;
        }

        bool snap = !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        _drag.Move(position.X, snap);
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

        Point position = e.GetPosition(this);
        TimelineHit hit = TimelineEdit.HitLanes(timeline, position.X, position.Y);
        if (FindChoices(timeline, hit, position) is not null && e.Delta.Y != 0)
        {
            int step = e.Delta.Y < 0 ? 1 : -1;
            ChoicesStepped?.Invoke(hit.Item!, step);
            e.Handled = true;
            return;
        }

        TimelineInput.Wheel(timeline, e, position.X);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Timeline is { } timeline)
        {
            TimelineInput.Keys(timeline, e);
        }
    }

    /// <summary>Picks the item under the right button unless it is picked already, so a menu acts on what was picked, then asks for the menu.</summary>
    private void PressRight(TimelineViewModel timeline, TimelineHit hit, Point position)
    {
        if (hit.Item is { IsSelected: false } item)
        {
            timeline.Select(item);
        }

        Focus();
        double time = timeline.Range.ToTime(position.X);
        MenuRequested?.Invoke(hit, time);
    }

    /// <summary>Where the triangle of the item hit is, when the point is on it; null otherwise.</summary>
    private static Rect? FindChoices(TimelineViewModel timeline, TimelineHit hit, Point position)
    {
        if (hit.Item is not { HasChoices: true } item || hit.Row is not { } row)
        {
            return null;
        }

        double left = Math.Round(timeline.Range.ToX(item.Start));
        double right = Math.Round(timeline.Range.ToX(item.End));
        Rect span = new(left, row.Top, Math.Max(right - left, 0), row.Lane.Height);
        Rect triangle = ClipPainter.FindChoices(span);
        return triangle.Contains(position) ? triangle : null;
    }

    private void DrawRow(DrawingContext context, TimelineViewModel timeline, TimelineRow row, Rect area, StyledColors colors, double pulse)
    {
        if (row.Lane.IsRaised || row.Depth > 0)
        {
            Color raised = ThemeColors.Mix(colors.Base, colors.Deep, 0.55);
            context.DrawRectangle(TimelineDrawing.Brush(raised), null, area);
        }
        else if (row.Lane.IsHeld)
        {
            Color held = ThemeColors.Mix(colors.Base, colors.Deep, 0.5);
            context.DrawRectangle(TimelineDrawing.Brush(held), null, area);
        }

        using DrawingContext.PushedState clip = context.PushClip(area);
        TimelineDrawing.Grid(context, _ticks, timeline.Range, area, colors.Line);
        Color tint = ThemeColors.Find(this, row.Lane.Tint);
        if (row.Lane.Blocked is { } blocked)
        {
            DrawBlocked(context, area, blocked, tint, colors);
        }

        LanePaint paint = new()
        {
            Tint = tint,
            Panel = colors.Panel,
            Text = colors.Text,
            MutedText = colors.MutedText,
            Hint = colors.Hint,
            Ink = colors.Ink,
            Pulse = pulse,
            PixelsPerUnit = timeline.Range.PixelsPerUnit,
        };
        foreach (TimelineItem item in row.Lane.Items)
        {
            if (item.GetDrawnEnd(timeline.Range.PixelsPerUnit) < timeline.Range.MinTime || item.Start > timeline.Range.MaxTime)
            {
                continue;
            }

            double end = item.GetDrawnEnd(timeline.Range.PixelsPerUnit);
            double left = Math.Round(timeline.Range.ToX(item.Start));
            double right = Math.Round(timeline.Range.ToX(end));
            Rect span = new(left, area.Top, Math.Max(right - left, 0), area.Height);
            ILaneItemPainter painter = TimelinePainters.Find(item.Kind);
            painter.Paint(context, item, span, paint);
        }

        TimelineDrawing.HorizontalLine(context, colors.Line, area.Bottom - 1, area.Left, area.Right);
    }

    /// <summary>
    /// A lane that takes no items: thin stripes of its colour across it at 135 degrees, lighter than its ground, and why on a chip at
    /// the left of the view, so the reason reads wherever the lane is scrolled.
    /// </summary>
    private static void DrawBlocked(DrawingContext context, Rect area, string reason, Color tint, StyledColors colors)
    {
        Color wash = ThemeColors.Fade(tint, 0.06);
        context.DrawRectangle(TimelineDrawing.Brush(wash), null, area);
        Color stripe = ThemeColors.Fade(tint, 0.16);
        IPen pen = TimelineDrawing.Pen(stripe, 1);
        double step = 9;
        for (double offset = -area.Height; offset < area.Width + area.Height; offset += step)
        {
            Point from = new(area.X + offset, area.Bottom);
            Point to = new(area.X + offset + area.Height, area.Top);
            context.DrawLine(pen, from, to);
        }

        FormattedText text = TimelineDrawing.Text(reason, 11, colors.MutedText, FontWeight.Medium);
        double width = text.Width + 16;
        double height = text.Height + 6;
        Rect chip = new(area.X + 10, area.Y + Math.Round((area.Height - height) / 2), width, height);
        context.DrawRectangle(TimelineDrawing.Brush(colors.Panel), TimelineDrawing.Pen(stripe, 1), chip, 3, 3);
        context.DrawText(text, new Point(chip.X + 8, chip.Y + 3));
    }

    /// <summary>
    /// Shows a resize arrow over the edges of what can be resized, and the hand over what can be moved. The cursors are kept, so
    /// moving over the same thing sets the same cursor, which changes nothing; each change sets the system's cursor.
    /// </summary>
    private void UpdateCursor(Point position)
    {
        if (Timeline is not { } timeline)
        {
            return;
        }

        TimelineHit hit = TimelineEdit.HitLanes(timeline, position.X, position.Y);
        Cursor = hit.Kind switch
        {
            TimelineHitKind.ItemStart or TimelineHitKind.ItemEnd => _resize,
            TimelineHitKind.Item when hit.Item is { CanMove: true } => _hand,
            _ => Cursor.Default,
        };
    }
}

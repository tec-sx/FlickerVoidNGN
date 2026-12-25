using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Controls.Timelines;

/// <summary>
/// What a timeline draws over all its lanes at once (rule R28): the regions' bands from top to bottom, washed and outlined by
/// their state with queued ones pulsing on the beat, the region being drawn, and the position line. It takes no clicks: the
/// lanes and the ruler under it read the pointer.
/// </summary>
public sealed class TimelineOverlay : TimelineControl
{
    public static readonly StyledProperty<bool> ShowsPositionProperty = AvaloniaProperty.Register<TimelineOverlay, bool>(nameof(ShowsPosition), true);

    static TimelineOverlay()
    {
        AffectsRender<TimelineOverlay>(ShowsPositionProperty);
        IsHitTestVisibleProperty.OverrideDefaultValue<TimelineOverlay>(false);
    }

    public TimelineOverlay()
    {
        ClipToBounds = true;
    }

    public bool ShowsPosition
    {
        get => GetValue(ShowsPositionProperty);
        set => SetValue(ShowsPositionProperty, value);
    }

    protected override bool DrawsPosition => true;

    protected override void Draw(DrawingContext context)
    {
        if (Timeline is not { } timeline)
        {
            return;
        }

        Rect bounds = new(Bounds.Size);
        StyledColors colors = StyledColors.Read(this);
        double pulse = Pulse;
        if (timeline.ShadedUntil > 0)
        {
            DrawShade(context, timeline, bounds, colors);
        }

        foreach (TimelineRegion region in timeline.Regions)
        {
            Rect band = GetBand(timeline, region.Start, region.End, bounds);
            if (band.Width <= 0 || band.Right < 0 || band.Left > bounds.Width)
            {
                continue;
            }

            Color tint = ThemeColors.Find(this, region.Tint);
            StyledColors tinted = colors.WithTint(tint);
            RegionDrawing.DrawBand(context, region, band, tinted, pulse);
        }

        if (timeline.Draft is { } draft)
        {
            Rect band = GetBand(timeline, draft.Start, draft.End, bounds);
            RegionDrawing.DrawDraft(context, band, colors.Accent);
        }

        if (!ShowsPosition)
        {
            return;
        }

        double time = TimelineDrawing.PositionOf(timeline);
        double x = timeline.Range.ToX(time);
        TimelineDrawing.Position(context, x, bounds.Height, 0, null, colors.Accent, colors.AccentInk);
    }

    /// <summary>The shaded stretch with a line where it ends.</summary>
    private static void DrawShade(DrawingContext context, TimelineViewModel timeline, Rect bounds, StyledColors colors)
    {
        Rect shade = GetBand(timeline, 0, timeline.ShadedUntil, bounds);
        Color wash = ThemeColors.Fade(colors.Accent, 0.07);
        Color edge = ThemeColors.Fade(colors.Accent, 0.7);
        context.DrawRectangle(TimelineDrawing.Brush(wash), null, shade);
        TimelineDrawing.VerticalLine(context, edge, shade.Right, 0, bounds.Height);
    }

    private static Rect GetBand(TimelineViewModel timeline, double start, double end, Rect bounds)
    {
        double left = Math.Round(timeline.Range.ToX(start));
        double right = Math.Round(timeline.Range.ToX(end));
        return new Rect(left, 0, Math.Max(right - left, 0), bounds.Height);
    }
}

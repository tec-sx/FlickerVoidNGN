using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>The Compression tab's ruler: seconds across the clip, a tick each tenth, and the playhead's time on an accent tag.</summary>
public sealed class ClipErrorRuler : Control
{
    public static readonly StyledProperty<double> DurationProperty = AvaloniaProperty.Register<ClipErrorRuler, double>(nameof(Duration));

    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<ClipErrorRuler, double>(nameof(Progress));

    private const double LabelSpacing = 60;

    private static readonly IBrush Ink = new SolidColorBrush(Color.FromRgb(0x9A, 0x90, 0x80));
    private static readonly Pen TickPen = new(new SolidColorBrush(Color.FromRgb(0x3A, 0x32, 0x2A)), 1);
    private static readonly IBrush Accent = new SolidColorBrush(Color.FromRgb(0xF5, 0xA6, 0x39));
    private static readonly IBrush AccentInk = new SolidColorBrush(Color.FromRgb(0x1A, 0x12, 0x0A));

    static ClipErrorRuler()
    {
        AffectsRender<ClipErrorRuler>(DurationProperty, ProgressProperty);
    }

    /// <summary>The clip's length in seconds.</summary>
    public double Duration
    {
        get => GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    /// <summary>Where the playhead stands, from 0 to 1.</summary>
    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        if (Duration <= 0 || bounds.Width <= 0)
        {
            return;
        }

        double perSecond = bounds.Width / Duration;
        double step = ChooseStep(perSecond);
        for (double time = 0; time <= Duration + 1e-6; time += step)
        {
            double x = Math.Round(time * perSecond) + 0.5;
            context.DrawLine(TickPen, new Point(x, bounds.Height - 6), new Point(x, bounds.Height));
            FormattedText label = MakeText(time.ToString("0.0", CultureInfo.InvariantCulture), Ink);
            context.DrawText(label, new Point(x + 3, (bounds.Height - label.Height) / 2));
        }

        double playhead = bounds.Width * Math.Clamp(Progress, 0, 1);
        string now = (Progress * Duration).ToString("0.00", CultureInfo.InvariantCulture);
        FormattedText tag = MakeText(now, AccentInk);
        Rect box = new(playhead - (tag.Width / 2) - 4, 2, tag.Width + 8, bounds.Height - 4);
        context.FillRectangle(Accent, box, 3);
        context.DrawText(tag, new Point(box.X + 4, (bounds.Height - tag.Height) / 2));
    }

    /// <summary>The seconds between labels: the smallest of a tenth, a fifth, a half or whole seconds that leaves them room.</summary>
    private static double ChooseStep(double perSecond)
    {
        double[] steps = [0.1, 0.2, 0.5, 1, 2, 5, 10];
        foreach (double step in steps)
        {
            if (step * perSecond >= LabelSpacing)
            {
                return step;
            }
        }

        return 10;
    }

    private static FormattedText MakeText(string text, IBrush brush)
    {
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 10, brush);
    }
}

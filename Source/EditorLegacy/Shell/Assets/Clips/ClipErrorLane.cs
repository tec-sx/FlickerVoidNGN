using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Timelines;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>
/// A lane of the Compression tab: a joint's error over the clip as heat cells, green when small and red at the tolerance, or the
/// largest error as a curve under a dashed tolerance line; a line marks the playhead. It follows the error ruler's zoom, in the
/// theme's colours.
/// </summary>
public sealed class ClipErrorLane : Control
{
    public static readonly StyledProperty<float[]?> ErrorsProperty = AvaloniaProperty.Register<ClipErrorLane, float[]?>(nameof(Errors));

    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<ClipErrorLane, double>(nameof(Progress));

    public static readonly StyledProperty<double> AllowedProperty = AvaloniaProperty.Register<ClipErrorLane, double>(nameof(Allowed), 0.001);

    public static readonly StyledProperty<bool> IsCurveProperty = AvaloniaProperty.Register<ClipErrorLane, bool>(nameof(IsCurve));

    public static readonly StyledProperty<TimeRange?> RangeProperty = AvaloniaProperty.Register<ClipErrorLane, TimeRange?>(nameof(Range));

    public static readonly StyledProperty<double> DurationProperty = AvaloniaProperty.Register<ClipErrorLane, double>(nameof(Duration), 1);

    private const double Inset = 4;

    /// <summary>How many shades the heat is drawn in, each one brush.</summary>
    private const int Shades = 32;

    private static readonly DashStyle Dashes = new([4, 3], 0);
    private static readonly Typeface LabelFace = Typeface.Default;

    private IBrush[]? _heat;
    private Pen? _playhead;
    private Pen? _curve;
    private Pen? _tolerance;
    private IBrush? _label;

    static ClipErrorLane()
    {
        AffectsRender<ClipErrorLane>(ErrorsProperty, ProgressProperty, AllowedProperty, IsCurveProperty, DurationProperty);
    }

    public ClipErrorLane()
    {
        ClipToBounds = true;
    }

    /// <summary>The error at each frame, in metres.</summary>
    public float[]? Errors
    {
        get => GetValue(ErrorsProperty);
        set => SetValue(ErrorsProperty, value);
    }

    /// <summary>Where the playhead stands, from 0 to 1 of the clip.</summary>
    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>The tolerance in metres: the heat's red and the curve's dashed line.</summary>
    public double Allowed
    {
        get => GetValue(AllowedProperty);
        set => SetValue(AllowedProperty, value);
    }

    /// <summary>Whether the errors are drawn as a curve rather than heat cells.</summary>
    public bool IsCurve
    {
        get => GetValue(IsCurveProperty);
        set => SetValue(IsCurveProperty, value);
    }

    /// <summary>The seconds the ruler above shows, which the lane follows as it zooms and pans; without one the lane shows the whole clip.</summary>
    public TimeRange? Range
    {
        get => GetValue(RangeProperty);
        set => SetValue(RangeProperty, value);
    }

    /// <summary>The clip's length in seconds, over which the errors and the playhead spread.</summary>
    public double Duration
    {
        get => GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        if (Errors is { Length: > 0 } errors)
        {
            if (IsCurve)
            {
                DrawCurve(context, bounds, errors);
            }
            else
            {
                DrawHeat(context, bounds, errors);
            }
        }

        double progress = Math.Clamp(Progress, 0, 1);
        double at = ToX(progress * Duration, bounds.Width);
        double x = Math.Round(at) + 0.5;
        _playhead ??= new Pen(ThemeColors.Brush(this, "EditorAccentBrush"), 1);
        context.DrawLine(_playhead, new Point(x, 0), new Point(x, bounds.Height));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RangeProperty)
        {
            if (change.OldValue is TimeRange old)
            {
                old.Changed -= InvalidateVisual;
            }

            if (change.NewValue is TimeRange range)
            {
                range.Changed += InvalidateVisual;
            }

            InvalidateVisual();
        }
        else if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            _heat = null;
            _playhead = null;
            _curve = null;
            _tolerance = null;
            _label = null;
        }
    }

    /// <summary>The heat's share of an error: none at 0, the tolerance's red from 1.</summary>
    public static double ToShare(double error, double allowed)
    {
        if (allowed <= 0)
        {
            return 0;
        }

        return Math.Clamp(error / allowed, 0, 1);
    }

    /// <summary>Where in the lane a time falls: on the ruler's range, else across the clip.</summary>
    private double ToX(double time, double width)
    {
        if (Range is { Span: > 0 } range)
        {
            return (time - range.MinTime) / range.Span * width;
        }

        double duration = Math.Max(Duration, 1e-6);
        return time / duration * width;
    }

    private void DrawHeat(DrawingContext context, Rect bounds, float[] errors)
    {
        IBrush[] heat = _heat ??= MakeHeat();
        double top = bounds.Top + 3;
        double height = Math.Max(bounds.Height - 6, 1);
        double frameTime = Duration / errors.Length;
        for (int frame = 0; frame < errors.Length; frame++)
        {
            double start = ToX(frame * frameTime, bounds.Width);
            double end = ToX((frame + 1) * frameTime, bounds.Width);
            double left = Math.Floor(start);
            double right = Math.Floor(end);
            if (right < 0 || left > bounds.Width)
            {
                continue;
            }

            double share = ToShare(errors[frame], Allowed);
            int shade = (int)Math.Round(share * (Shades - 1));
            Rect cell = new(left, top, Math.Max(right - left, 1), height);
            context.FillRectangle(heat[shade], cell);
        }
    }

    private void DrawCurve(DrawingContext context, Rect bounds, float[] errors)
    {
        double highest = Allowed * 1.25;
        foreach (float error in errors)
        {
            highest = Math.Max(highest, error);
        }

        _curve ??= new Pen(ThemeColors.Brush(this, "EditorAccentBrush"), 1.5);
        _label ??= ThemeColors.Brush(this, "EditorHintBrush");
        if (_tolerance is null)
        {
            Color red = ThemeColors.Find(this, "EditorMeterPeakBrush");
            Color faded = Color.FromArgb(0x90, red.R, red.G, red.B);
            SolidColorBrush brush = new(faded);
            _tolerance = new Pen(brush, 1, Dashes);
        }

        double top = bounds.Top + Inset;
        double height = Math.Max(bounds.Height - (2 * Inset), 1);
        double tolerance = top + ((1 - (Allowed / highest)) * height);
        context.DrawLine(_tolerance, new Point(0, tolerance), new Point(bounds.Width, tolerance));
        string label = ClipCompressionViewModel.FormatMillimetres((float)Allowed);
        FormattedText text = new(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelFace, 10, _label);
        context.DrawText(text, new Point(bounds.Width - text.Width - 4, tolerance - text.Height));
        double step = errors.Length > 1 ? Duration / (errors.Length - 1) : 0;
        StreamGeometry geometry = new();
        using (StreamGeometryContext line = geometry.Open())
        {
            for (int frame = 0; frame < errors.Length; frame++)
            {
                double x = ToX(frame * step, bounds.Width);
                double y = top + ((1 - (errors[frame] / highest)) * height);
                Point point = new(x, y);
                if (frame == 0)
                {
                    line.BeginFigure(point, isFilled: false);
                }
                else
                {
                    line.LineTo(point);
                }
            }

            line.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, _curve, geometry);
    }

    /// <summary>A brush for each shade of the theme's heat ramp, from none to the tolerance, so the cells share them.</summary>
    private IBrush[] MakeHeat()
    {
        IReadOnlyList<IGradientStop> stops = [];
        if (this.TryFindResource("EditorHeatBrush", ActualThemeVariant, out object? found) && found is IGradientBrush gradient)
        {
            stops = [.. gradient.GradientStops.OrderBy(static stop => stop.Offset)];
        }

        IBrush[] brushes = new IBrush[Shades];
        for (int shade = 0; shade < Shades; shade++)
        {
            double share = shade / (double)(Shades - 1);
            Color color = Sample(stops, share);
            brushes[shade] = new ImmutableSolidColorBrush(color);
        }

        return brushes;
    }

    private static Color Sample(IReadOnlyList<IGradientStop> stops, double share)
    {
        if (stops.Count == 0)
        {
            return Colors.Gray;
        }

        if (share <= stops[0].Offset)
        {
            return stops[0].Color;
        }

        for (int index = 1; index < stops.Count; index++)
        {
            IGradientStop to = stops[index];
            if (share <= to.Offset)
            {
                IGradientStop from = stops[index - 1];
                double amount = (share - from.Offset) / Math.Max(to.Offset - from.Offset, 1e-6);
                return Mix(from.Color, to.Color, amount);
            }
        }

        return stops[^1].Color;
    }

    private static Color Mix(Color from, Color to, double amount)
    {
        byte red = (byte)(from.R + ((to.R - from.R) * amount));
        byte green = (byte)(from.G + ((to.G - from.G) * amount));
        byte blue = (byte)(from.B + ((to.B - from.B) * amount));
        return Color.FromRgb(red, green, blue);
    }
}

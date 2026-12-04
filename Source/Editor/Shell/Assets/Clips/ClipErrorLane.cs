using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>
/// A lane of the Compression tab: a joint's error over the clip as heat cells, green when small and red at the tolerance, or the
/// largest error as a curve under a dashed tolerance line; a line marks the playhead.
/// </summary>
public sealed class ClipErrorLane : Control
{
    public static readonly StyledProperty<float[]?> ErrorsProperty = AvaloniaProperty.Register<ClipErrorLane, float[]?>(nameof(Errors));

    public static readonly StyledProperty<double> ProgressProperty = AvaloniaProperty.Register<ClipErrorLane, double>(nameof(Progress));

    public static readonly StyledProperty<double> AllowedProperty = AvaloniaProperty.Register<ClipErrorLane, double>(nameof(Allowed), 0.001);

    public static readonly StyledProperty<bool> IsCurveProperty = AvaloniaProperty.Register<ClipErrorLane, bool>(nameof(IsCurve));

    private const double Inset = 4;

    private static readonly Color Low = Color.FromRgb(0x5C, 0x6E, 0x2E);
    private static readonly Color Middle = Color.FromRgb(0xB8, 0x8A, 0x2A);
    private static readonly Color High = Color.FromRgb(0xE0, 0x55, 0x3D);
    private static readonly IBrush Playhead = new SolidColorBrush(Color.FromRgb(0xF5, 0xA6, 0x39));
    private static readonly Pen PlayheadPen = new(Playhead, 1);
    private static readonly Pen CurvePen = new(new SolidColorBrush(Color.FromRgb(0xF5, 0xA6, 0x39)), 1.5);
    private static readonly Pen TolerancePen = new(new SolidColorBrush(Color.FromArgb(0x90, 0xE0, 0x55, 0x3D)), 1, new DashStyle([4, 3], 0));
    private static readonly IBrush LabelBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0x90, 0x80));
    private static readonly Typeface LabelFace = Typeface.Default;

    static ClipErrorLane()
    {
        AffectsRender<ClipErrorLane>(ErrorsProperty, ProgressProperty, AllowedProperty, IsCurveProperty);
    }

    /// <summary>The error at each frame, in metres.</summary>
    public float[]? Errors
    {
        get => GetValue(ErrorsProperty);
        set => SetValue(ErrorsProperty, value);
    }

    /// <summary>Where the playhead stands, from 0 to 1.</summary>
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

        double x = Math.Round(bounds.Width * Math.Clamp(Progress, 0, 1)) + 0.5;
        context.DrawLine(PlayheadPen, new Point(x, 0), new Point(x, bounds.Height));
    }

    /// <summary>The heat's colour of an error: green when none, amber at half the tolerance and red from the tolerance up.</summary>
    public static Color ToHeat(double error, double allowed)
    {
        double share = allowed > 0 ? Math.Clamp(error / allowed, 0, 1) : 0;
        if (share < 0.5)
        {
            return Mix(Low, Middle, share * 2);
        }

        return Mix(Middle, High, (share - 0.5) * 2);
    }

    private void DrawHeat(DrawingContext context, Rect bounds, float[] errors)
    {
        double top = bounds.Top + 3;
        double height = Math.Max(bounds.Height - 6, 1);
        double width = bounds.Width / errors.Length;
        for (int frame = 0; frame < errors.Length; frame++)
        {
            Color color = ToHeat(errors[frame], Allowed);
            double left = Math.Floor(frame * width);
            double right = Math.Floor((frame + 1) * width);
            Rect cell = new(left, top, Math.Max(right - left, 1), height);
            context.FillRectangle(new SolidColorBrush(color), cell);
        }
    }

    private void DrawCurve(DrawingContext context, Rect bounds, float[] errors)
    {
        double highest = Allowed * 1.25;
        foreach (float error in errors)
        {
            highest = Math.Max(highest, error);
        }

        double top = bounds.Top + Inset;
        double height = Math.Max(bounds.Height - (2 * Inset), 1);
        double tolerance = top + ((1 - (Allowed / highest)) * height);
        context.DrawLine(TolerancePen, new Point(0, tolerance), new Point(bounds.Width, tolerance));
        string label = ClipCompressionViewModel.FormatMillimetres((float)Allowed);
        FormattedText text = new(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, LabelFace, 10, LabelBrush);
        context.DrawText(text, new Point(bounds.Width - text.Width - 4, tolerance - text.Height));
        double step = errors.Length > 1 ? bounds.Width / (errors.Length - 1) : 0;
        StreamGeometry geometry = new();
        using (StreamGeometryContext line = geometry.Open())
        {
            for (int frame = 0; frame < errors.Length; frame++)
            {
                double y = top + ((1 - (errors[frame] / highest)) * height);
                Point point = new(frame * step, y);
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

        context.DrawGeometry(null, CurvePen, geometry);
    }

    private static Color Mix(Color from, Color to, double amount)
    {
        byte red = (byte)(from.R + ((to.R - from.R) * amount));
        byte green = (byte)(from.G + ((to.G - from.G) * amount));
        byte blue = (byte)(from.B + ((to.B - from.B) * amount));
        return Color.FromRgb(red, green, blue);
    }
}

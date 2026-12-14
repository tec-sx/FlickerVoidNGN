using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Controls.Mix;

/// <summary>
/// A level meter: a bar on the base colour that rises with the loudest sample lately, green to 72% of its length and warming to
/// yellow by 92%, as the mixer of the designs draws it; across, or upward on the fader's scale. A held peak is a 2 px line at the loudest level since the
/// holds were cleared, green, or red once it reached full scale.
/// </summary>
public sealed class LevelMeter : Control
{
    public const double Lowest = -48;

    public static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(Level));

    public static readonly StyledProperty<bool> VerticalProperty = AvaloniaProperty.Register<LevelMeter, bool>(nameof(Vertical));

    public static readonly StyledProperty<double> HoldProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(Hold));

    public static readonly StyledProperty<bool> IsClippedProperty = AvaloniaProperty.Register<LevelMeter, bool>(nameof(IsClipped));

    public const double HoldThickness = 2;

    private IBrush? _ground;
    private IBrush? _across;
    private IBrush? _upward;
    private IBrush? _held;
    private IBrush? _clipped;

    static LevelMeter()
    {
        AffectsRender<LevelMeter>(LevelProperty, VerticalProperty, HoldProperty, IsClippedProperty);
    }

    /// <summary>The loudest level held, 0 to 1 and over; 0 draws no line.</summary>
    public double Hold
    {
        get => GetValue(HoldProperty);
        set => SetValue(HoldProperty, value);
    }

    public bool IsClipped
    {
        get => GetValue(IsClippedProperty);
        set => SetValue(IsClippedProperty, value);
    }

    public double Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public bool Vertical
    {
        get => GetValue(VerticalProperty);
        set => SetValue(VerticalProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        _ground ??= Solid("EditorFrameBrush");
        context.DrawRectangle(_ground, null, bounds, 1, 1);
        DrawLevel(context, bounds);
        DrawHold(context, bounds);
    }

    private void DrawLevel(DrawingContext context, Rect bounds)
    {
        double decibels = DecibelScale.FromLevel(Level);
        double position = Place(decibels);
        if (position <= 0)
        {
            return;
        }

        Rect lit;
        IBrush fill;
        if (Vertical)
        {
            _upward ??= Gradient(new RelativePoint(0, 1, RelativeUnit.Relative), new RelativePoint(0, 0, RelativeUnit.Relative));
            fill = _upward;
            double height = bounds.Height * position;
            lit = new Rect(0, bounds.Height - height, bounds.Width, height);
        }
        else
        {
            _across ??= Gradient(new RelativePoint(0, 0, RelativeUnit.Relative), new RelativePoint(1, 0, RelativeUnit.Relative));
            fill = _across;
            lit = new Rect(0, 0, bounds.Width * position, bounds.Height);
        }

        using DrawingContext.PushedState clip = context.PushClip(lit);
        context.DrawRectangle(fill, null, bounds, 1, 1);
    }

    /// <summary>How far along a level lights: an upright meter on the fader's scale beside it, one across from -48 to 0 dB.</summary>
    private double Place(double decibels)
    {
        if (Vertical)
        {
            return DecibelScale.ToFader(decibels);
        }

        return DecibelScale.ToPosition(decibels, Lowest, 0);
    }

    private void DrawHold(DrawingContext context, Rect bounds)
    {
        double decibels = DecibelScale.FromLevel(Hold);
        double position = Place(decibels);
        if (position <= 0)
        {
            return;
        }

        IBrush brush;
        if (IsClipped)
        {
            _clipped ??= Solid("EditorMeterPeakBrush");
            brush = _clipped;
        }
        else
        {
            _held ??= Solid("EditorMeterBrush");
            brush = _held;
        }

        Rect line;
        if (Vertical)
        {
            double top = Math.Clamp(bounds.Height * (1 - position), 0, bounds.Height - HoldThickness);
            line = new Rect(0, top, bounds.Width, HoldThickness);
        }
        else
        {
            double left = Math.Clamp((bounds.Width * position) - HoldThickness, 0, bounds.Width - HoldThickness);
            line = new Rect(left, 0, HoldThickness, bounds.Height);
        }

        context.DrawRectangle(brush, null, line);
    }

    /// <summary>The brushes are kept between frames, as a meter draws on every one, and made again when the theme changes.</summary>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            _ground = null;
            _across = null;
            _upward = null;
            _held = null;
            _clipped = null;
        }
    }

    private IBrush Solid(string key)
    {
        Color color = ThemeColors.Find(this, key);
        SolidColorBrush brush = new(color);
        return brush.ToImmutable();
    }

    private IBrush Gradient(RelativePoint start, RelativePoint end)
    {
        Color green = ThemeColors.Find(this, "EditorMeterBrush");
        Color yellow = ThemeColors.Find(this, "EditorMeterWarnBrush");
        LinearGradientBrush fill = new()
        {
            StartPoint = start,
            EndPoint = end,
            GradientStops = { new GradientStop(green, 0), new GradientStop(green, 0.72), new GradientStop(yellow, 0.92) },
        };
        return fill.ToImmutable();
    }
}

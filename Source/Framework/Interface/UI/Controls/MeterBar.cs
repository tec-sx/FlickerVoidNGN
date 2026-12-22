using System;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// A bar that shows a value against its most, such as health or a scan's progress: <see cref="Fill"/> over <see cref="Background"/>,
/// from the left, or from the bottom when it stands, whole or in <see cref="Segments"/> with gaps between them. It draws itself in
/// a few rectangles, only when a value changes, and makes no garbage as it moves.
/// </summary>
public sealed class MeterBar : Noesis.FrameworkElement
{
    /// <summary>The most segments drawn, or one a unit of the bar's length when that is fewer.</summary>
    public const int MostSegments = 256;

    public static readonly Noesis.DependencyProperty ValueProperty = Noesis.DependencyProperty.Register(
        nameof(Value),
        typeof(float),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(0f, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty MaximumProperty = Noesis.DependencyProperty.Register(
        nameof(Maximum),
        typeof(float),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(1f, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty FillProperty = Noesis.DependencyProperty.Register(
        nameof(Fill),
        typeof(Noesis.Brush),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(Noesis.Brushes.White, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty BackgroundProperty = Noesis.DependencyProperty.Register(
        nameof(Background),
        typeof(Noesis.Brush),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(null, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty SegmentsProperty = Noesis.DependencyProperty.Register(
        nameof(Segments),
        typeof(int),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(0, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty GapProperty = Noesis.DependencyProperty.Register(
        nameof(Gap),
        typeof(float),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(2f, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly Noesis.DependencyProperty OrientationProperty = Noesis.DependencyProperty.Register(
        nameof(Orientation),
        typeof(Noesis.Orientation),
        typeof(MeterBar),
        new Noesis.FrameworkPropertyMetadata(Noesis.Orientation.Horizontal, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    public float Value
    {
        get
        {
            return NativeValues.GetFloat(this, ValueProperty);
        }
        set
        {
            NativeValues.SetFloat(this, ValueProperty, value);
        }
    }

    public float Maximum
    {
        get
        {
            return NativeValues.GetFloat(this, MaximumProperty);
        }
        set
        {
            SetValue(MaximumProperty, value);
        }
    }

    public Noesis.Brush? Fill
    {
        get
        {
            return (Noesis.Brush?)GetValue(FillProperty);
        }
        set
        {
            SetValue(FillProperty, value);
        }
    }

    /// <summary>What the empty part shows; none leaves it clear.</summary>
    public Noesis.Brush? Background
    {
        get
        {
            return (Noesis.Brush?)GetValue(BackgroundProperty);
        }
        set
        {
            SetValue(BackgroundProperty, value);
        }
    }

    /// <summary>How many parts the bar is cut in; 0 draws it whole.</summary>
    public int Segments
    {
        get
        {
            return NativeValues.GetInt(this, SegmentsProperty);
        }
        set
        {
            SetValue(SegmentsProperty, value);
        }
    }

    /// <summary>The room between two segments.</summary>
    public float Gap
    {
        get
        {
            return NativeValues.GetFloat(this, GapProperty);
        }
        set
        {
            SetValue(GapProperty, value);
        }
    }

    /// <summary>Lying, it fills from the left; standing, from the bottom.</summary>
    public Noesis.Orientation Orientation
    {
        get
        {
            return (Noesis.Orientation)NativeValues.GetInt(this, OrientationProperty);
        }
        set
        {
            SetValue(OrientationProperty, value);
        }
    }

    /// <summary>How much of the bar is filled, from 0 to 1.</summary>
    public float Fraction
    {
        get
        {
            float maximum = Maximum;
            if (!(maximum > 0))
            {
                return 0;
            }

            float fraction = Value / maximum;
            if (float.IsNaN(fraction))
            {
                return 0;
            }

            return Math.Clamp(fraction, 0, 1);
        }
    }

    protected override void OnRender(Noesis.DrawingContext context)
    {
        bool standing = Orientation == Noesis.Orientation.Vertical;
        float length = ActualWidth;
        float across = ActualHeight;
        if (standing)
        {
            length = ActualHeight;
            across = ActualWidth;
        }

        if (length <= 0 || across <= 0)
        {
            return;
        }

        Noesis.Brush? fill = Fill;
        Noesis.Brush? background = Background;
        float fraction = Fraction;
        int most = Math.Max((int)MathF.Min(length, MostSegments), 1);
        int segments = Math.Clamp(Segments, 1, most);
        float gap = 0;
        if (segments > 1)
        {
            gap = MathF.Max(Gap, 0);
        }

        float segment = (length - (gap * (segments - 1))) / segments;
        if (segment <= 0)
        {
            return;
        }

        float filledSegments = fraction * segments;
        for (int i = 0; i < segments; i++)
        {
            float start = i * (segment + gap);
            float filled = Math.Clamp(filledSegments - i, 0, 1) * segment;
            if (background is not null && filled < segment)
            {
                Draw(context, background, start + filled, segment - filled, across, length, standing);
            }

            if (fill is not null && filled > 0)
            {
                Draw(context, fill, start, filled, across, length, standing);
            }
        }
    }

    /// <summary>A rectangle along the bar from a start for a length, the whole way across it.</summary>
    private static void Draw(Noesis.DrawingContext context, Noesis.Brush brush, float start, float size, float across, float length, bool standing)
    {
        Noesis.Rect rectangle = new Noesis.Rect(start, 0, size, across);
        if (standing)
        {
            rectangle = new Noesis.Rect(0, length - start - size, across, size);
        }

        context.DrawRectangle(brush, null, rectangle);
    }
}

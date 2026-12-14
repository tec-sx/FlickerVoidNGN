using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls.Timelines;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>A sound's waveform drawn small, as a clip draws its own, in a colour; nothing when its peaks are unknown.</summary>
public sealed class WavePreview : Control
{
    public static readonly StyledProperty<float[]?> PeaksProperty = AvaloniaProperty.Register<WavePreview, float[]?>(nameof(Peaks));

    public static readonly StyledProperty<Color> TintProperty = AvaloniaProperty.Register<WavePreview, Color>(nameof(Tint), Colors.Gray);

    static WavePreview()
    {
        AffectsRender<WavePreview>(PeaksProperty, TintProperty);
    }

    public float[]? Peaks
    {
        get => GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    public Color Tint
    {
        get => GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Peaks is { } peaks)
        {
            Rect bounds = new(Bounds.Size);
            ClipPainter.DrawWave(context, peaks, bounds, Tint);
        }
    }
}

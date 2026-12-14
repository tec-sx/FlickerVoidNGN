using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Controls.Mix;

/// <summary>
/// A thin volume bar for the status bar, as the designs draw the master volume there: a 4 px track filled in the accent up to the
/// volume on the faders' scale, -60 dB at the left end (silent) to 0 dB at the right. Drag or click to set; double-click for 0 dB.
/// </summary>
public sealed class VolumeBar : Control
{
    public static readonly StyledProperty<double> DecibelsProperty =
        AvaloniaProperty.Register<VolumeBar, double>(nameof(Decibels), defaultBindingMode: BindingMode.TwoWay);

    private const double Minimum = -60;

    private const double TrackHeight = 4;

    private bool _dragging;

    static VolumeBar()
    {
        AffectsRender<VolumeBar>(DecibelsProperty);
    }

    public double Decibels
    {
        get => GetValue(DecibelsProperty);
        set => SetValue(DecibelsProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        IBrush track = DecibelScale.Brush(this, "EditorDeepBrush", Brushes.Black);
        IBrush fill = DecibelScale.Brush(this, "EditorAccentBrush", Brushes.Orange);
        double top = (Bounds.Height - TrackHeight) / 2;
        Rect all = new(0, top, Bounds.Width, TrackHeight);
        context.DrawRectangle(track, null, all, 2, 2);
        double along = Math.Clamp((Decibels - Minimum) / -Minimum, 0, 1);
        context.DrawRectangle(fill, null, new Rect(0, top, Bounds.Width * along, TrackHeight), 2, 2);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs args)
    {
        base.OnPointerPressed(args);
        if (args.ClickCount == 2)
        {
            Decibels = 0;
            return;
        }

        _dragging = true;
        args.Pointer.Capture(this);
        Set(args.GetPosition(this).X);
        args.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs args)
    {
        base.OnPointerMoved(args);
        if (_dragging)
        {
            Set(args.GetPosition(this).X);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args)
    {
        base.OnPointerReleased(args);
        _dragging = false;
        args.Pointer.Capture(null);
    }

    private void Set(double x)
    {
        double along = Math.Clamp(x / Math.Max(1, Bounds.Width), 0, 1);
        Decibels = Math.Round(Minimum + (along * -Minimum));
    }
}

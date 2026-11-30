using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace FlickerVoid.Engine.Ui.Stages;

/// <summary>
/// Shows a <see cref="Stage"/> at the control's place and size, shown only while the control is, and turns it as the pointer drags across.
/// The control itself draws only its background: the game's interface draws the stage over it.
/// </summary>
public sealed class StageView : Control
{
    public static readonly StyledProperty<Stage?> StageProperty = AvaloniaProperty.Register<StageView, Stage?>(nameof(Stage));

    private Point? _dragFrom;

    public StageView()
    {
        Background = Brushes.Transparent;
    }

    public Stage? Stage
    {
        get => GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    /// <summary>Drawn under the stage; transparent by default so the whole control takes the drag.</summary>
    public IBrush? Background { get; set; }

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        context.FillRectangle(Background!, bounds);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StageProperty)
        {
            if (change.OldValue is Stage old)
            {
                old.IsShown = false;
            }

            UpdateStage();
        }
        else if (change.Property == IsVisibleProperty)
        {
            UpdateStage();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        LayoutUpdated += HandleLayoutUpdated;
        UpdateStage();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        LayoutUpdated -= HandleLayoutUpdated;
        UpdateStage();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _dragFrom = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragFrom is not { } from || Stage is null)
        {
            return;
        }

        Point to = e.GetPosition(this);
        double pixels = to.X - from.X;
        Stage.Drag((float)pixels);
        _dragFrom = to;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragFrom = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragFrom = null;
    }

    // Any layout pass may move the control without changing its own bounds, which are relative to its parent.
    private void HandleLayoutUpdated(object? sender, EventArgs e) => UpdateStage();

    /// <summary>Shows the stage while the control is on screen, at the control's place and size in pixels.</summary>
    private void UpdateStage()
    {
        Stage? stage = Stage;
        if (stage is null)
        {
            return;
        }

        TopLevel? top = TopLevel.GetTopLevel(this);
        Point? corner = null;
        if (top is not null)
        {
            corner = this.TranslatePoint(default, top);
        }

        if (corner is not { } origin)
        {
            stage.IsShown = false;
            return;
        }

        double scaling = top!.RenderScaling;
        Rect bounds = new(origin, Bounds.Size);
        PixelRect area = PixelRect.FromRect(bounds, scaling);
        stage.Area = area;
        stage.IsShown = IsEffectivelyVisible && area.Width > 0 && area.Height > 0;
    }
}

using System.Drawing;

using FlickerVoid.Engine.Ui.Stages;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// Shows a <see cref="Stages.Stage"/> at the element's place and size while the element is visible, and turns it as the pointer
/// drags across. The element draws only its transparent background, which takes the drag; the game's interface draws the stage over it.
/// </summary>
public sealed class StageView : Noesis.FrameworkElement
{
    public static readonly Noesis.DependencyProperty StageProperty = Noesis.DependencyProperty.Register(
        nameof(Stage),
        typeof(Stage),
        typeof(StageView),
        new Noesis.PropertyMetadata(null, OnStageChanged));

    private Noesis.Point? _dragFrom;

    public StageView()
    {
        LayoutUpdated += (_, _) => UpdateStage();
        IsVisibleChanged += (_, _) => UpdateStage();
        Loaded += (_, _) => UpdateStage();
        Unloaded += (_, _) => UpdateStage();
        MouseLeftButtonDown += HandlePressed;
        MouseMove += HandleMoved;
        MouseLeftButtonUp += HandleReleased;
        LostMouseCapture += (_, _) => _dragFrom = null;
    }

    public Stage? Stage
    {
        get => (Stage?)GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    protected override void OnRender(Noesis.DrawingContext context)
    {
        Noesis.Rect bounds = new(0, 0, ActualWidth, ActualHeight);
        context.DrawRectangle(Noesis.Brushes.Transparent, null, bounds);
    }

    private static void OnStageChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        if (change.OldValue is Stage old)
        {
            old.IsShown = false;
        }

        ((StageView)element).UpdateStage();
    }

    private void HandlePressed(object sender, Noesis.MouseButtonEventArgs e)
    {
        _dragFrom = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    private void HandleMoved(object sender, Noesis.MouseEventArgs e)
    {
        if (_dragFrom is not { } from || Stage is null)
        {
            return;
        }

        Noesis.Point to = e.GetPosition(this);
        Stage.Drag(to.X - from.X);
        _dragFrom = to;
    }

    private void HandleReleased(object sender, Noesis.MouseButtonEventArgs e)
    {
        _dragFrom = null;
        ReleaseMouseCapture();
    }

    /// <summary>Shows the stage while the element is on screen, at the element's place and size in pixels.</summary>
    private void UpdateStage()
    {
        Stage? stage = Stage;
        if (stage is null)
        {
            return;
        }

        if (!IsLoaded)
        {
            stage.IsShown = false;
            return;
        }

        Noesis.Point corner = PointToScreen(new Noesis.Point(0, 0));
        int x = (int)MathF.Round(corner.X);
        int y = (int)MathF.Round(corner.Y);
        int width = (int)MathF.Round(ActualWidth);
        int height = (int)MathF.Round(ActualHeight);
        stage.Area = new Rectangle(x, y, width, height);
        stage.IsShown = IsVisible && width > 0 && height > 0;
    }
}

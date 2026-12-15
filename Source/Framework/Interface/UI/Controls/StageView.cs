using Straylight.Framework.Interface.UI.Stages;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Shows a <see cref="Stages.Stage"/> at its place and size while it is on screen, followed as it moves (a page sliding in), and turns
/// the stage's turntables as the pointer drags across it. It draws only a clear background, which takes the drags; the interface lays
/// the stage's picture over it.
/// </summary>
public sealed class StageView : Noesis.FrameworkElement
{
    public static readonly Noesis.DependencyProperty StageProperty = Noesis.DependencyProperty.Register(
        nameof(Stage),
        typeof(Stage),
        typeof(StageView),
        new Noesis.PropertyMetadata(null, OnStageChanged));

    private Noesis.Point _dragFrom;
    private bool _dragging;

    public StageView()
    {
        MouseLeftButtonDown += HandlePressed;
        MouseMove += HandleMoved;
        MouseLeftButtonUp += HandleReleased;
        LostMouseCapture += HandleLostCapture;
    }

    public Stage? Stage
    {
        get
        {
            return (Stage?)GetValue(StageProperty);
        }
        set
        {
            SetValue(StageProperty, value);
        }
    }

    protected override void OnRender(Noesis.DrawingContext context)
    {
        Noesis.Rect bounds = new Noesis.Rect(0, 0, ActualWidth, ActualHeight);
        context.DrawRectangle(Noesis.Brushes.Transparent, null, bounds);
    }

    private static void OnStageChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        StageView view = (StageView)element;
        Stage? old = change.OldValue as Stage;
        if (old is not null && ReferenceEquals(old.Viewer, view))
        {
            old.Viewer = null;
        }

        Stage? stage = change.NewValue as Stage;
        if (stage is not null && !stage.Destroyed)
        {
            stage.Viewer = view;
        }
    }

    private void HandlePressed(object sender, Noesis.MouseButtonEventArgs e)
    {
        _dragFrom = e.GetPosition(this);
        _dragging = true;
        CaptureMouse();
        e.Handled = true;
    }

    private void HandleMoved(object sender, Noesis.MouseEventArgs e)
    {
        Stage? stage = Stage;
        if (!_dragging || stage is null)
        {
            return;
        }

        Noesis.Point to = e.GetPosition(this);
        stage.Drag(to.X - _dragFrom.X);
        _dragFrom = to;
    }

    private void HandleReleased(object sender, Noesis.MouseButtonEventArgs e)
    {
        _dragging = false;
        ReleaseMouseCapture();
    }

    private void HandleLostCapture(object sender, Noesis.MouseEventArgs e)
    {
        _dragging = false;
    }
}

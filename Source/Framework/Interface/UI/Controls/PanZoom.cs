using System;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Holds content larger than itself, such as a map: dragging with the left button moves it and the wheel scales it about the
/// pointer, between <see cref="MinZoom"/> and <see cref="MaxZoom"/>. <see cref="Center"/> is the point of the content at the
/// middle, kept on the content, and with <see cref="Zoom"/> it binds both ways, so a view model can centre on the player. Both are
/// held within their limits at each layout, so a centre given before the content is laid out, or with its new size, stays. The
/// content keeps its own size, is moved by a render transform and is clipped to the decorator.
/// </summary>
public sealed class PanZoom : Noesis.Decorator
{
    /// <summary>How much one notch of the wheel (120) scales the content.</summary>
    public const float WheelStep = 1.2f;

    private const float LeastZoom = 0.01f;

    public static readonly Noesis.DependencyProperty ZoomProperty = Noesis.DependencyProperty.Register(
        nameof(Zoom),
        typeof(float),
        typeof(PanZoom),
        new Noesis.FrameworkPropertyMetadata(1f, Noesis.FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnViewChanged));

    public static readonly Noesis.DependencyProperty CenterProperty = Noesis.DependencyProperty.Register(
        nameof(Center),
        typeof(Noesis.Point),
        typeof(PanZoom),
        new Noesis.FrameworkPropertyMetadata(new Noesis.Point(0, 0), Noesis.FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnViewChanged));

    public static readonly Noesis.DependencyProperty MinZoomProperty = Noesis.DependencyProperty.Register(
        nameof(MinZoom),
        typeof(float),
        typeof(PanZoom),
        new Noesis.PropertyMetadata(0.5f, OnViewChanged));

    public static readonly Noesis.DependencyProperty MaxZoomProperty = Noesis.DependencyProperty.Register(
        nameof(MaxZoom),
        typeof(float),
        typeof(PanZoom),
        new Noesis.PropertyMetadata(4f, OnViewChanged));

    public static readonly Noesis.DependencyProperty BackgroundProperty = Noesis.DependencyProperty.Register(
        nameof(Background),
        typeof(Noesis.Brush),
        typeof(PanZoom),
        new Noesis.FrameworkPropertyMetadata(Noesis.Brushes.Transparent, Noesis.FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly Noesis.MatrixTransform _transform = new Noesis.MatrixTransform();
    private Noesis.Point _dragFrom;
    private bool _dragging;

    public PanZoom()
    {
        MouseLeftButtonDown += HandlePressed;
        MouseMove += HandleMoved;
        MouseLeftButtonUp += HandleReleased;
        MouseWheel += HandleWheel;
        LostMouseCapture += HandleLostCapture;
        ClipToBounds = true;
    }

    /// <summary>A brush under the content that takes the drags where the content has none; transparent by default.</summary>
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

    public float Zoom
    {
        get
        {
            return (float)GetValue(ZoomProperty);
        }
        set
        {
            SetValue(ZoomProperty, value);
        }
    }

    /// <summary>The point of the content, in its own units, at the middle of the decorator.</summary>
    public Noesis.Point Center
    {
        get
        {
            return (Noesis.Point)GetValue(CenterProperty);
        }
        set
        {
            SetValue(CenterProperty, value);
        }
    }

    public float MinZoom
    {
        get
        {
            return (float)GetValue(MinZoomProperty);
        }
        set
        {
            SetValue(MinZoomProperty, value);
        }
    }

    public float MaxZoom
    {
        get
        {
            return (float)GetValue(MaxZoomProperty);
        }
        set
        {
            SetValue(MaxZoomProperty, value);
        }
    }

    /// <summary>Where a point of the content shows on the decorator, in its units.</summary>
    public Noesis.Point ToView(Noesis.Point content)
    {
        float zoom = Hold(Zoom);
        Noesis.Point center = Center;
        float x = (ActualWidth / 2) + ((content.X - center.X) * zoom);
        float y = (ActualHeight / 2) + ((content.Y - center.Y) * zoom);
        return new Noesis.Point(x, y);
    }

    /// <summary>Which point of the content shows at a point of the decorator.</summary>
    public Noesis.Point ToContent(Noesis.Point view)
    {
        float zoom = Hold(Zoom);
        Noesis.Point center = Center;
        float x = center.X + ((view.X - (ActualWidth / 2)) / zoom);
        float y = center.Y + ((view.Y - (ActualHeight / 2)) / zoom);
        return new Noesis.Point(x, y);
    }

    protected override Noesis.Size MeasureOverride(Noesis.Size availableSize)
    {
        Noesis.UIElement? child = Child;
        if (child is null)
        {
            return new Noesis.Size(0, 0);
        }

        child.Measure(new Noesis.Size(float.PositiveInfinity, float.PositiveInfinity));
        Noesis.Size desired = child.DesiredSize;
        float width = availableSize.Width;
        if (float.IsInfinity(width))
        {
            width = desired.Width;
        }

        float height = availableSize.Height;
        if (float.IsInfinity(height))
        {
            height = desired.Height;
        }

        return new Noesis.Size(width, height);
    }

    protected override Noesis.Size ArrangeOverride(Noesis.Size finalSize)
    {
        Noesis.UIElement? child = Child;
        if (child is not null)
        {
            child.RenderTransform = _transform;
            Noesis.Size desired = child.DesiredSize;
            child.Arrange(new Noesis.Rect(0, 0, desired.Width, desired.Height));
        }

        Apply(finalSize);
        return finalSize;
    }

    protected override void OnRender(Noesis.DrawingContext context)
    {
        Noesis.Rect bounds = new Noesis.Rect(0, 0, ActualWidth, ActualHeight);
        context.DrawRectangle(Background, null, bounds);
    }

    private static void OnViewChanged(Noesis.DependencyObject element, Noesis.DependencyPropertyChangedEventArgs change)
    {
        PanZoom panZoom = (PanZoom)element;
        panZoom.InvalidateArrange();
    }

    /// <summary>The zoom between the limits, whichever of them is the smaller, and above nothing; one for what is no number.</summary>
    private float Hold(float zoom)
    {
        float first = MinZoom;
        float second = MaxZoom;
        float least = float.MaxNumber(float.MinNumber(first, second), LeastZoom);
        float most = float.MaxNumber(float.MaxNumber(first, second), least);
        if (!float.IsFinite(zoom))
        {
            zoom = 1;
        }

        return Math.Clamp(zoom, least, most);
    }

    private static float HoldPoint(float place, float most)
    {
        if (!float.IsFinite(place))
        {
            return 0;
        }

        return Math.Clamp(place, 0, most);
    }

    /// <summary>Holds the zoom within its limits and the centre on the content as last measured, and moves the content to match.</summary>
    private void Apply(Noesis.Size size)
    {
        float zoom = Hold(Zoom);
        if (zoom != Zoom)
        {
            Zoom = zoom;
        }

        Noesis.Point center = Center;
        Noesis.Size content = new Noesis.Size(0, 0);
        Noesis.UIElement? child = Child;
        if (child is not null)
        {
            content = child.DesiredSize;
        }

        float x = HoldPoint(center.X, content.Width);
        float y = HoldPoint(center.Y, content.Height);
        if (x != center.X || y != center.Y)
        {
            Center = new Noesis.Point(x, y);
        }

        float offsetX = (size.Width / 2) - (x * zoom);
        float offsetY = (size.Height / 2) - (y * zoom);
        _transform.Matrix = new Noesis.Matrix(zoom, 0, 0, zoom, offsetX, offsetY);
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
        if (!_dragging)
        {
            return;
        }

        Noesis.Point to = e.GetPosition(this);
        float zoom = Hold(Zoom);
        Noesis.Point center = Center;
        Center = new Noesis.Point(center.X - ((to.X - _dragFrom.X) / zoom), center.Y - ((to.Y - _dragFrom.Y) / zoom));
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

    /// <summary>Scales the content about the pointer: the point of the content under it stays under it.</summary>
    private void HandleWheel(object sender, Noesis.MouseWheelEventArgs e)
    {
        Noesis.Point pointer = e.GetPosition(this);
        Noesis.Point held = ToContent(pointer);
        float notches = e.Delta / 120f;
        float scaled = Hold(Zoom) * MathF.Pow(WheelStep, notches);
        float zoom = Hold(scaled);
        float x = held.X - ((pointer.X - (ActualWidth / 2)) / zoom);
        float y = held.Y - ((pointer.Y - (ActualHeight / 2)) / zoom);
        Zoom = zoom;
        Center = new Noesis.Point(x, y);
        e.Handled = true;
    }
}

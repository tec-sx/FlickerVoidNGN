using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>A drawing of the vehicle beside the rows it is about, on the panels' squared paper and drawn again after each edit.</summary>
public abstract class VehicleDrawing : Control
{
    public static readonly StyledProperty<VehicleFile?> VehicleProperty = AvaloniaProperty.Register<VehicleDrawing, VehicleFile?>(nameof(Vehicle));

    protected const double DrawingWidth = 296;

    private readonly double _height;

    static VehicleDrawing()
    {
        AffectsRender<VehicleDrawing>(VehicleProperty);
    }

    protected VehicleDrawing(double height)
    {
        _height = height;
    }

    public VehicleFile? Vehicle
    {
        get { return GetValue(VehicleProperty); }
        set { SetValue(VehicleProperty, value); }
    }

    protected Color Accent { get; private set; }

    protected Color Plane { get; private set; }

    protected Color Guide { get; private set; }

    protected Color Words { get; private set; }

    /// <summary>How much larger the drawing stands than it is laid out.</summary>
    protected double Scale
    {
        get { return Bounds.Width / DrawingWidth; }
    }

    public override void Render(DrawingContext context)
    {
        VehicleFile? vehicle = Vehicle;
        if (vehicle is null || Bounds.Width <= 0)
        {
            return;
        }

        Accent = ThemeColors.Find(this, "EditorAccentBrush");
        Plane = ThemeColors.Find(this, "EditorDiagramPlaneBrush");
        Guide = ThemeColors.Find(this, "EditorGuideBrush");
        Words = ThemeColors.Find(this, "EditorDiagramTextBrush");
        Matrix larger = Matrix.CreateScale(Scale, Scale);
        using DrawingContext.PushedState scaled = context.PushTransform(larger);
        LandscapeDrawing.Paper(context, this, DrawingWidth, _height);
        Draw(context, vehicle);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(DrawingWidth * 1.4, availableSize.Width);
        return new Size(width, _height * width / DrawingWidth);
    }

    protected abstract void Draw(DrawingContext context, VehicleFile vehicle);
}

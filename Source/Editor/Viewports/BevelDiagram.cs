using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Viewports;

/// <summary>A hatched section and an oblique view of the same bevel strip.</summary>
public sealed class BevelDiagram : Control
{
    public static readonly StyledProperty<BevelProfile> ProfileProperty =
        AvaloniaProperty.Register<BevelDiagram, BevelProfile>(nameof(Profile));

    private const double DrawingWidth = 258;
    public const double DrawingHeight = 190;

    static BevelDiagram()
    {
        AffectsRender<BevelDiagram>(ProfileProperty);
    }

    public BevelProfile Profile
    {
        get { return GetValue(ProfileProperty); }
        set { SetValue(ProfileProperty, value); }
    }

    public override void Render(DrawingContext context)
    {
        BevelProfile profile = Profile;
        if (profile.Segments < 1 || profile.Segments > 8 || !double.IsFinite(profile.Width) || profile.Width < 0)
        {
            return;
        }

        Color grid = ThemeColors.Find(this, "EditorDiagramGridBrush");
        IPen gridPen = TimelineDrawing.Pen(grid, 1);
        for (double x = Bounds.Width / 2 % 12; x < Bounds.Width; x += 12)
        {
            context.DrawLine(gridPen, new Point(x, 0), new Point(x, Bounds.Height));
        }

        for (double y = Bounds.Height / 2 % 12; y < Bounds.Height; y += 12)
        {
            context.DrawLine(gridPen, new Point(0, y), new Point(Bounds.Width, y));
        }

        double scale = Math.Min(Bounds.Width / DrawingWidth, Bounds.Height / DrawingHeight);
        double left = (Bounds.Width - DrawingWidth * scale) / 2;
        double top = (Bounds.Height - DrawingHeight * scale) / 2;
        Matrix placement = new Matrix(scale, 0, 0, scale, left, top);
        using DrawingContext.PushedState transform = context.PushTransform(placement);
        Color line = ThemeColors.Find(this, "EditorLineBrush");
        Color text = ThemeColors.Find(this, "EditorDiagramTextBrush");
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        Color plane = ThemeColors.Find(this, "EditorDiagramPlaneBrush");
        Color dark = ThemeColors.Find(this, "EditorDiagramBrush");
        TimelineDrawing.VerticalLine(context, line, 130, 29, 155);
        double pixels = profile.Width > 0 ? Math.Min(850, 82 / profile.Width) : 0;
        int count = profile.Segments + 1;
        Span<Point> section = stackalloc Point[count];
        Span<Point> edge = stackalloc Point[count];
        for (int row = 0; row < count; row++)
        {
            Point point = profile.PointAt(row);
            section[row] = new Point(109 + point.X * pixels, 54 + point.Y * pixels);
            edge[row] = new Point(202 + point.X * pixels * 0.67, 75 + point.Y * pixels * 0.67);
        }

        DrawSection(context, section, profile.Measure, plane, dark, accent);
        DrawEdge(context, edge, plane, dark, accent);
        Caption(context, "SECTION", 64, 172, text);
        Caption(context, "EDGE", 193, 172, text);
    }

    private void DrawSection(DrawingContext context, ReadOnlySpan<Point> points, string measure, Color plane, Color dark, Color accent)
    {
        Color guide = ThemeColors.Find(this, "EditorGuideBrush");
        Color face = ThemeColors.Mix(plane, dark, 0.3);
        Color hatch = ThemeColors.Mix(guide, face, 0.45);
        IPen stripes = TimelineDrawing.Pen(hatch, 0.6);
        StreamGeometry shape = Face(points, 17, 143);
        IBrush fill = TimelineDrawing.Brush(face);
        context.DrawGeometry(fill, null, shape);
        using (context.PushGeometryClip(shape))
        {
            for (int x = 17; x < 190; x += 8)
            {
                context.DrawLine(stripes, new Point(x, 54), new Point(x - 70, 143));
            }
        }

        double start = points[0].X;
        IPen line = TimelineDrawing.Pen(guide, 1);
        IPen dotted = TimelineDrawing.Pen(guide, 1, true);
        context.DrawLine(dotted, points[0], new Point(109, 54));
        context.DrawLine(dotted, new Point(109, 54), points[^1]);
        context.DrawLine(line, new Point(start, 27), new Point(start, 48));
        context.DrawLine(line, new Point(109, 27), new Point(109, 48));
        context.DrawLine(line, new Point(start, 32), new Point(109, 32));
        context.DrawLine(line, new Point(start - 3, 35), new Point(start + 3, 29));
        context.DrawLine(line, new Point(106, 35), new Point(112, 29));
        double middle = Math.Min(90, (start + 109) / 2);
        Caption(context, measure, middle, 16, accent, 12);
        IPen outline = TimelineDrawing.Pen(accent, 1.6);
        context.DrawLine(outline, new Point(17, 54), points[0]);
        context.DrawLine(outline, points[^1], new Point(109, 143));
        DrawStrip(context, points, dark, outline, 2.45);
    }

    private void DrawEdge(DrawingContext context, ReadOnlySpan<Point> points, Color plane, Color dark, Color accent)
    {
        Color light = ThemeColors.Find(this, "EditorDiagramLightBrush");
        Color top = ThemeColors.Mix(accent, plane, 0.35);
        Color front = ThemeColors.Mix(plane, dark, 0.45);
        Color line = ThemeColors.Mix(accent, plane, 0.72);
        IPen rim = TimelineDrawing.Pen(line, 1);
        IPen seam = TimelineDrawing.Pen(top, 0.8);
        DrawPlane(context, new Point(142, 75), points[0], top, rim);
        DrawPlane(context, points[^1], new Point(202, 141), plane, rim);
        for (int i = 1; i < points.Length; i++)
        {
            Point from = points[i - 1];
            Point to = points[i];
            double slope = Math.Atan2(to.Y - from.Y, to.X - from.X);
            double illumination = 0.55 + 0.45 * Math.Cos(2 * slope - 1);
            Color face = ThemeColors.Mix(light, top, illumination);
            DrawPlane(context, from, to, face, seam);
        }

        StreamGeometry shape = Face(points, 142, 141);
        IBrush fill = TimelineDrawing.Brush(front);
        context.DrawGeometry(fill, rim, shape);
        IPen outline = TimelineDrawing.Pen(accent, 1.6);
        DrawStrip(context, points, dark, outline, 1.9);
    }

    private static void DrawPlane(DrawingContext context, Point from, Point to, Color color, IPen outline)
    {
        Point offset = new Point(40, -32);
        StreamGeometry shape = new StreamGeometry();
        using (StreamGeometryContext figure = shape.Open())
        {
            figure.BeginFigure(from, true);
            figure.LineTo(to);
            figure.LineTo(to + offset);
            figure.LineTo(from + offset);
            figure.EndFigure(true);
        }

        IBrush fill = TimelineDrawing.Brush(color);
        context.DrawGeometry(fill, outline, shape);
    }

    private static StreamGeometry Face(ReadOnlySpan<Point> points, double left, double bottom)
    {
        StreamGeometry shape = new StreamGeometry();
        using StreamGeometryContext figure = shape.Open();
        figure.BeginFigure(new Point(left, points[0].Y), true);
        foreach (Point point in points)
        {
            figure.LineTo(point);
        }

        figure.LineTo(new Point(points[^1].X, bottom));
        figure.LineTo(new Point(left, bottom));
        figure.EndFigure(true);
        return shape;
    }

    private static void DrawStrip(DrawingContext context, ReadOnlySpan<Point> points, Color dark, IPen outline, double radius)
    {
        for (int i = 1; i < points.Length; i++)
        {
            context.DrawLine(outline, points[i - 1], points[i]);
        }

        IBrush fill = TimelineDrawing.Brush(dark);
        foreach (Point point in points)
        {
            context.DrawEllipse(fill, outline, point, radius, radius);
        }
    }

    private static void Caption(DrawingContext context, string text, double x, double y, Color color, double size = 10.5)
    {
        FormattedText caption = TimelineDrawing.Text(text, size, color, FontWeight.Medium);
        Point origin = new Point(x - caption.Width / 2, y - caption.Height / 2);
        context.DrawText(caption, origin);
    }
}

using System.ComponentModel;
using System.Globalization;
using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <summary>A dimensioned sketch of the Architect's current opening or wall, in the maker's own geometry.</summary>
public sealed partial class ArchitectDiagram : Control
{
    private const double DrawingWidth = 258;
    private const double DrawingHeight = 190;
    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<Vector2> _left = new List<Vector2>();
    private readonly List<Vector2> _right = new List<Vector2>();
    private ArchitectToolsViewModel? _tools;
    private IBrush _paper = null!;
    private IBrush _text = null!;
    private IBrush _plane = null!;
    private IBrush _accent = null!;
    private LinearGradientBrush _wash = null!;
    private IPen _grid = null!;
    private IPen _border = null!;
    private IPen _guide = null!;
    private IPen _measure = null!;
    private IPen _light = null!;
    private IPen _dashes = null!;
    private IPen _edge = null!;

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(DrawingWidth, availableSize.Width);
        return new Size(width, DrawingHeight * width / DrawingWidth);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _paper = ThemeColors.Brush(this, "EditorDiagramBrush");
        _text = ThemeColors.Brush(this, "EditorDiagramTextBrush");
        _plane = ThemeColors.Brush(this, "EditorDiagramPlaneBrush");
        _accent = ThemeColors.Brush(this, "EditorAccentBrush");
        IBrush grid = ThemeColors.Brush(this, "EditorDiagramGridBrush");
        IBrush border = ThemeColors.Brush(this, "EditorLineBrush");
        IBrush guide = ThemeColors.Brush(this, "EditorGuideBrush");
        IBrush light = ThemeColors.Brush(this, "EditorDiagramLightBrush");
        Color warm = ThemeColors.Find(this, "EditorDiagramLightBrush");
        Color top = ThemeColors.Fade(warm, 0.22);
        Color bottom = ThemeColors.Fade(warm, 0.04);
        GradientStop first = new GradientStop(top, 0);
        GradientStop last = new GradientStop(bottom, 1);
        _wash = new LinearGradientBrush();
        _wash.StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative);
        _wash.EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative);
        _wash.GradientStops.Add(first);
        _wash.GradientStops.Add(last);
        _grid = new Pen(grid);
        _border = new Pen(border);
        _guide = new Pen(guide, 1, DashStyle.Dash);
        _measure = new Pen(guide);
        _light = new Pen(light);
        _dashes = new Pen(light, 1, DashStyle.Dash);
        _edge = new Pen(_accent, 1.6);
        Follow(DataContext as ArchitectToolsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Follow(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
        {
            Follow(DataContext as ArchitectToolsViewModel);
        }
    }

    private void Follow(ArchitectToolsViewModel? tools)
    {
        if (_tools is not null)
        {
            _tools.PropertyChanged -= Refresh;
        }

        _tools = tools;
        if (tools is not null)
        {
            tools.PropertyChanged += Refresh;
        }

        InvalidateVisual();
    }

    private void Refresh(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName))
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        ArchitectMode? mode = _tools?.Mode;
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (mode is null || width < 2 || height < 2)
        {
            return;
        }

        Rect paper = new Rect(0.5, 0.5, width - 1, height - 1);
        context.DrawRectangle(_paper, _border, paper, 5, 5);
        for (double x = (width / 2) % 12; x < width - 1; x += 12)
        {
            Line(context, _grid, x, 2, x, height - 2);
        }

        for (double y = (height / 2) % 12; y < height - 1; y += 12)
        {
            Line(context, _grid, 2, y, width - 2, y);
        }

        double scale = Math.Min(width / DrawingWidth, height / DrawingHeight);
        Matrix place = Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation((width - DrawingWidth * scale) / 2, 0);
        using DrawingContext.PushedState drawing = context.PushTransform(place);
        PlanOpening? opening = mode.EditedOpening;
        PlanWall? wall = mode.SelectedWall;
        if (opening is not null)
        {
            DrawOpening(context, mode, opening);
        }
        else if (wall is not null)
        {
            DrawWall(context, mode, wall);
        }
    }

    private void DrawWall(DrawingContext context, ArchitectMode mode, PlanWall wall)
    {
        if (!PlanGeometry.TryGetPath(mode.Storey, wall, _path))
        {
            return;
        }

        int last = _path.Count - 1;
        Vector2 chord = _path[last] - _path[0];
        float length = chord.Length();
        if (length < 0.0001f)
        {
            return;
        }

        PlanGeometry.GetSides(mode.Plan, mode.Storey, wall, _path, _left, _right);
        Vector2 middle = (_path[0] + _path[last]) / 2;
        Vector2 along = chord / length;
        Vector2 across = PlanGeometry.Left(along);
        float halfWidth = length / 2;
        float halfHeight = Math.Abs(wall.Bulge) / 2;
        ProjectWall(_path, middle, along, across, wall.Bulge, ref halfWidth, ref halfHeight);
        ProjectWall(_left, middle, along, across, wall.Bulge, ref halfWidth, ref halfHeight);
        ProjectWall(_right, middle, along, across, wall.Bulge, ref halfWidth, ref halfHeight);
        double scale = Math.Min(104 / halfWidth, 49 / halfHeight);
        double start = 129 - length * scale / 2;
        double end = 129 + length * scale / 2;
        double y = 89 - wall.Bulge * scale / 2;
        double peak = 178 - y;
        string title = "STRAIGHT";
        if (wall.IsArc)
        {
            string side = wall.Bulge < 0 ? "OUT" : "IN";
            title = side + " · " + last.ToString(CultureInfo.InvariantCulture) + " SEGMENTS";
        }

        Label(context, title, 129, 14, _text, 10.5);
        Line(context, _guide, start, y, start, 158);
        Line(context, _guide, end, y, end, 158);
        Line(context, _guide, start, y, end, y);
        Dimension(context, start, end, 155);
        StreamGeometry band = new StreamGeometry();
        using (StreamGeometryContext shape = band.Open())
        {
            Point first = WallPoint(_left[0], scale);
            shape.BeginFigure(first, true);
            for (int i = 1; i <= last; i++)
            {
                Point point = WallPoint(_left[i], scale);
                shape.LineTo(point);
            }

            for (int i = last; i >= 0; i--)
            {
                Point point = WallPoint(_right[i], scale);
                shape.LineTo(point);
            }

            shape.EndFigure(true);
        }

        context.DrawGeometry(_plane, _edge, band);
        for (int i = 0; i <= last; i++)
        {
            Point left = WallPoint(_left[i], scale);
            Point right = WallPoint(_right[i], scale);
            context.DrawLine(_measure, left, right);
            if (i > 0)
            {
                Point from = WallPoint(_path[i - 1], scale);
                Point to = WallPoint(_path[i], scale);
                context.DrawLine(_dashes, from, to);
            }
        }

        Dot(context, start, y);
        Dot(context, end, y);
        if (wall.IsArc)
        {
            Line(context, _edge, 129, y, 129, peak);
            Line(context, _edge, 125, y, 133, y);
            Dot(context, 129, peak);
            if (Math.Abs(peak - y) > 30)
            {
                double rise = Math.Abs(wall.Bulge);
                string amount = Metres(rise);
                Label(context, amount, 159, 89, _accent);
            }
        }

        string chordText = Metres(length) + " chord";
        Label(context, chordText, 129, 172, _text);
    }

    // Turn the actual plan onto its chord, keeping the mitres at either end in the drawing.
    private static void ProjectWall(List<Vector2> path, Vector2 middle, Vector2 along, Vector2 across, float bulge,
        ref float halfWidth, ref float halfHeight)
    {
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 delta = path[i] - middle;
            float x = Vector2.Dot(delta, along);
            float y = Vector2.Dot(delta, across) - bulge / 2;
            path[i] = new Vector2(x, y);
            float extentX = Math.Abs(x);
            float extentY = Math.Abs(y);
            halfWidth = Math.Max(halfWidth, extentX);
            halfHeight = Math.Max(halfHeight, extentY);
        }
    }

    private static Point WallPoint(Vector2 point, double scale)
    {
        return new Point(129 + point.X * scale, 89 + point.Y * scale);
    }

    private static string Metres(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture) + " m";
    }

    private static void Line(DrawingContext context, IPen pen, double x1, double y1, double x2, double y2)
    {
        Point from = new Point(x1, y1);
        Point to = new Point(x2, y2);
        context.DrawLine(pen, from, to);
    }

    private void Dimension(DrawingContext context, double start, double end, double y)
    {
        Line(context, _measure, start, y, end, y);
        Line(context, _measure, start - 3, y + 3, start + 3, y - 3);
        Line(context, _measure, end - 3, y + 3, end + 3, y - 3);
    }

    private void Dot(DrawingContext context, double x, double y)
    {
        Point point = new Point(x, y);
        context.DrawEllipse(_paper, _edge, point, 3.3, 3.3);
    }

    private static void Label(DrawingContext context, string text, double x, double y, IBrush brush, double size = 12)
    {
        FormattedText label = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);
        Point position = new Point(x - label.Width / 2, y - label.Height / 2);
        context.DrawText(label, position);
    }
}

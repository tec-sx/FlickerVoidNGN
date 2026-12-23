using System;
using System.Collections.Generic;
using System.Numerics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Viewports;

/// <summary>A river from its spring to its mouth from the side: how its surface sinks, its falls, how long it is and how far it comes down.</summary>
public sealed class RiverProfile : Control
{
    public static readonly StyledProperty<IReadOnlyList<Vector2>?> CourseProperty = AvaloniaProperty.Register<RiverProfile, IReadOnlyList<Vector2>?>(nameof(Course));

    private const double DrawingWidth = 258;
    private const double DrawingHeight = 76;
    private const double Left = 12;
    private const double Right = DrawingWidth - 48;
    private const double Top = 12;
    private const double Foot = DrawingHeight - 24;

    // A surface that sinks so many metres each metre along it is a fall.
    private const double FallSlope = 0.42;

    static RiverProfile()
    {
        AffectsRender<RiverProfile>(CourseProperty);
    }

    /// <summary>Metres along the river and the surface's height there, down it.</summary>
    public IReadOnlyList<Vector2>? Course
    {
        get { return GetValue(CourseProperty); }
        set { SetValue(CourseProperty, value); }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(DrawingWidth, availableSize.Width);
        return new Size(width, DrawingHeight * width / DrawingWidth);
    }

    public override void Render(DrawingContext context)
    {
        IReadOnlyList<Vector2>? course = Course;
        if (Bounds.Width <= 0 || course is null || course.Count < 2)
        {
            return;
        }

        double scale = Bounds.Width / DrawingWidth;
        using DrawingContext.PushedState scaled = context.PushTransform(Matrix.CreateScale(scale, scale));
        LandscapeDrawing.Paper(context, this, DrawingWidth, DrawingHeight);
        Color accent = ThemeColors.Find(this, "EditorAccentBrush");
        Color plane = ThemeColors.Find(this, "EditorDiagramPlaneBrush");
        Color guide = ThemeColors.Find(this, "EditorGuideBrush");
        Color text = ThemeColors.Find(this, "EditorDiagramTextBrush");
        Vector2 spring = course[0];
        Vector2 mouth = course[course.Count - 1];
        double length = Math.Max(mouth.X, 0.1);
        double fall = spring.Y - mouth.Y;
        StreamGeometry body = new StreamGeometry();
        StreamGeometry line = new StreamGeometry();
        using (StreamGeometryContext fill = body.Open())
        using (StreamGeometryContext surface = line.Open())
        {
            fill.BeginFigure(new Point(Left, Foot), true);
            for (int i = 0; i < course.Count; i++)
            {
                Point point = Find(course[i], length, spring.Y, fall);
                fill.LineTo(point);
                if (i == 0)
                {
                    surface.BeginFigure(point, false);
                }
                else
                {
                    surface.LineTo(point);
                }
            }

            fill.LineTo(new Point(Right, Foot));
            fill.EndFigure(true);
            surface.EndFigure(false);
        }

        context.DrawGeometry(TimelineDrawing.Brush(ThemeColors.Fade(plane, 0.55)), null, body);
        context.DrawGeometry(null, TimelineDrawing.Pen(accent, 1.6), line);
        IPen white = TimelineDrawing.Pen(text, 2.4);
        for (int i = 1; i < course.Count; i++)
        {
            Vector2 way = course[i] - course[i - 1];
            if (way.X > 0 && -way.Y / way.X > FallSlope)
            {
                context.DrawLine(white, Find(course[i - 1], length, spring.Y, fall), Find(course[i], length, spring.Y, fall));
            }
        }

        LandscapeDrawing.Measure(context, guide, text, Left, Right, DrawingHeight - 17, length.ToString("0") + " m");
        IPen pen = TimelineDrawing.Pen(guide, 1);
        double low = Find(mouth, length, spring.Y, fall).Y;
        double x = Right + 9;
        context.DrawLine(pen, new Point(x, Top), new Point(x, low));
        context.DrawLine(pen, new Point(x - 4, Top), new Point(x + 4, Top));
        context.DrawLine(pen, new Point(x - 4, low), new Point(x + 4, low));
        LandscapeDrawing.Caption(context, fall.ToString("0.0") + " m", x + 20, (Top + low) / 2, text, 10);
    }

    private static Point Find(Vector2 place, double length, double top, double fall)
    {
        double down = (top - place.Y) / Math.Max(fall, 1);
        return new Point(Left + (place.X / length * (Right - Left)), Top + (down * (Foot - Top - 6)));
    }
}

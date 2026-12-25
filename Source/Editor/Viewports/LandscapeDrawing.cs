using Avalonia;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Viewports;

/// <summary>What the Landscape panel's drawings share: their squared paper, a measure between two marks and a caption.</summary>
internal static class LandscapeDrawing
{
    private const double Square = 14;

    public static void Paper(DrawingContext context, StyledElement owner, double width, double height)
    {
        IBrush paper = ThemeColors.Brush(owner, "EditorDiagramBrush");
        Color grid = ThemeColors.Find(owner, "EditorDiagramGridBrush");
        Color line = ThemeColors.Find(owner, "EditorLineBrush");
        IPen border = TimelineDrawing.Pen(line, 1);
        context.DrawRectangle(paper, border, new Rect(0.5, 0.5, width - 1, height - 1), 3, 3);
        for (double x = Square; x < width; x += Square)
        {
            TimelineDrawing.VerticalLine(context, grid, x, 1, height - 1);
        }

        for (double y = Square; y < height; y += Square)
        {
            TimelineDrawing.HorizontalLine(context, grid, y, 1, width - 1);
        }
    }

    /// <summary>A line with a tick at each end and what it measures in its middle.</summary>
    public static void Measure(DrawingContext context, Color line, Color text, double from, double to, double y, string measure)
    {
        IPen pen = TimelineDrawing.Pen(line, 1);
        context.DrawLine(pen, new Point(from, y), new Point(to, y));
        context.DrawLine(pen, new Point(from, y - 4), new Point(from, y + 4));
        context.DrawLine(pen, new Point(to, y - 4), new Point(to, y + 4));
        Caption(context, measure, (from + to) / 2, y + 7, text, 10);
    }

    /// <summary>Words about their middle.</summary>
    public static void Caption(DrawingContext context, string words, double x, double y, Color color, double size)
    {
        FormattedText text = TimelineDrawing.Text(words, size, color);
        context.DrawText(text, new Point(x - (text.Width / 2), y - (text.Height / 2)));
    }
}

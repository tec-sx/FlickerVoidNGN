using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>
/// The bars along one edge of a view (rule R30), each on its <see cref="SideProperty"/>: the left ones packed from the left, the
/// right ones from the right, and the middle ones (stretched) between, centred, shrinking to their least width; a bar that does not
/// fit moves to the next row, so as the view narrows the bars never cover each other; a bar wider than the whole row folds to its
/// icons (<see cref="CompactClass"/>) until there is room for it again.
/// </summary>
public sealed class OverlayBars : Panel
{
    /// <summary>The class a bar too wide for the row is given, which the theme folds to its icons.</summary>
    public const string CompactClass = "compact";

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<OverlayBars, double>(nameof(Spacing), 8);

    /// <summary>The side a bar keeps to: left (the default), right, or centre for the middle.</summary>
    public static readonly AttachedProperty<HorizontalAlignment> SideProperty =
        AvaloniaProperty.RegisterAttached<OverlayBars, Control, HorizontalAlignment>("Side", HorizontalAlignment.Left);

    /// <summary>The width each folded bar asked for unfolded, which tells when there is room to unfold it.</summary>
    private readonly Dictionary<Control, double> _unfolded = [];

    static OverlayBars()
    {
        AffectsMeasure<OverlayBars>(SpacingProperty);
    }

    public static HorizontalAlignment GetSide(Control bar) => bar.GetValue(SideProperty);

    public static void SetSide(Control bar, HorizontalAlignment side) => bar.SetValue(SideProperty, side);

    /// <summary>The room between two bars, along a row and between rows.</summary>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Size unbounded = new(double.PositiveInfinity, availableSize.Height);
        foreach (Control child in Children)
        {
            child.Measure(unbounded);
        }

        double width = double.IsInfinity(availableSize.Width) ? SumWidths() : availableSize.Width;
        Fold(width, unbounded);
        List<List<Control>> rows = PlanRows(width);
        double height = MeasureHeight(rows);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        List<List<Control>> rows = PlanRows(finalSize.Width);
        double top = 0;
        foreach (List<Control> row in rows)
        {
            double height = row.Max(static bar => bar.DesiredSize.Height);
            ArrangeRow(row, top, height, finalSize.Width);
            top += height + Spacing;
        }

        return finalSize;
    }

    /// <summary>Folds the bars wider than the row to their icons, and unfolds the folded ones once the row has room for them.</summary>
    private void Fold(double width, Size unbounded)
    {
        foreach (Control bar in Children)
        {
            bool folded = _unfolded.TryGetValue(bar, out double unfolded);
            if (!folded && bar.IsVisible && bar.DesiredSize.Width > width)
            {
                _unfolded[bar] = bar.DesiredSize.Width;
                bar.Classes.Add(CompactClass);
                bar.Measure(unbounded);
            }
            else if (folded && unfolded <= width)
            {
                _unfolded.Remove(bar);
                bar.Classes.Remove(CompactClass);
                bar.Measure(unbounded);
            }
        }
    }

    /// <summary>The width a bar asks for: a middle bar its widest, or its desired width when it sets none.</summary>
    private static double GetWanted(Control bar)
    {
        if (GetOrder(bar) == 2 && !double.IsInfinity(bar.MaxWidth))
        {
            return bar.MaxWidth;
        }

        return bar.DesiredSize.Width;
    }

    /// <summary>The least width a bar takes in a row: a middle bar shrinks to its least width.</summary>
    private static double GetLeast(Control bar)
    {
        if (GetOrder(bar) == 2 && bar.MinWidth > 0)
        {
            return bar.MinWidth;
        }

        return GetWanted(bar);
    }

    private static int GetOrder(Control bar)
    {
        switch (GetSide(bar))
        {
            case HorizontalAlignment.Right:
                return 1;
            case HorizontalAlignment.Center:
            case HorizontalAlignment.Stretch:
                return 2;
            default:
                return 0;
        }
    }

    private double SumWidths()
    {
        double sum = 0;
        foreach (Control child in Children)
        {
            if (child.IsVisible)
            {
                sum += GetWanted(child) + Spacing;
            }
        }

        return Math.Max(0, sum - Spacing);
    }

    /// <summary>The bars in rows: the left ones, then the right, then the centred, each in the first row it fits in.</summary>
    private List<List<Control>> PlanRows(double width)
    {
        List<List<Control>> rows = [];
        List<double> used = [];
        IEnumerable<Control> ordered = Children.Where(static child => child.IsVisible).OrderBy(GetOrder);
        foreach (Control bar in ordered)
        {
            double least = GetLeast(bar);
            int fits = -1;
            for (int row = 0; row < rows.Count && fits < 0; row++)
            {
                if (used[row] + Spacing + least <= width)
                {
                    fits = row;
                }
            }

            if (fits < 0)
            {
                rows.Add([]);
                used.Add(-Spacing);
                fits = rows.Count - 1;
            }

            rows[fits].Add(bar);
            used[fits] += Spacing + least;
        }

        return rows;
    }

    private double MeasureHeight(List<List<Control>> rows)
    {
        double height = 0;
        foreach (List<Control> row in rows)
        {
            height += row.Max(static bar => bar.DesiredSize.Height) + Spacing;
        }

        return Math.Max(0, height - Spacing);
    }

    private void ArrangeRow(List<Control> row, double top, double height, double width)
    {
        double left = 0;
        double right = width;
        foreach (Control bar in row.Where(static bar => GetOrder(bar) == 0))
        {
            double wanted = GetWanted(bar);
            double barWidth = Math.Min(wanted, width);
            bar.Arrange(new Rect(left, top, barWidth, height));
            left += barWidth + Spacing;
        }

        foreach (Control bar in row.Where(static bar => GetOrder(bar) == 1))
        {
            double wanted = GetWanted(bar);
            double barWidth = Math.Min(wanted, width);
            right -= barWidth;
            bar.Arrange(new Rect(right, top, barWidth, height));
            right -= Spacing;
        }

        List<Control> centred = [.. row.Where(static bar => GetOrder(bar) == 2)];
        if (centred.Count == 0)
        {
            return;
        }

        double free = Math.Max(0, right - left);
        double share = (free - (Spacing * (centred.Count - 1))) / centred.Count;
        double together = centred.Sum(GetWanted) + (Spacing * (centred.Count - 1));
        double total = Math.Min(together, free);
        double start = (width - total) / 2;
        if (start < left || start + total > right)
        {
            start = left + ((free - total) / 2);
        }

        foreach (Control bar in centred)
        {
            double least = GetLeast(bar);
            double wanted = GetWanted(bar);
            double shared = Math.Min(wanted, share);
            double barWidth = Math.Max(least, shared);
            bar.Arrange(new Rect(start, top, barWidth, height));
            start += barWidth + Spacing;
        }
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

using Straylight.Editor.Inspector;

namespace Straylight.Editor.Controls;

/// <summary>Equal property cells, stacked when a signed value or a segment label would be clipped.</summary>
public sealed class NumberStrip : Panel
{
    private const double Gap = 5;
    private bool _stack;

    internal double InlineWidth { get; private set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        double widest = 0;
        double tallest = 0;
        int count = 0;
        Size unconstrained = new Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (Control child in Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            child.Measure(unconstrained);
            double width = child.DesiredSize.Width;
            if (child is DragNumberBox)
            {
                width = Math.Max(66, width);
            }

            widest = Math.Max(widest, width);
            tallest = Math.Max(tallest, child.DesiredSize.Height);
            count++;
        }

        if (count == 0)
        {
            InlineWidth = 0;
            return default;
        }

        InlineWidth = widest * count + Gap * (count - 1);
        _stack = InlineWidth > availableSize.Width;
        if (!_stack)
        {
            return new Size(InlineWidth, tallest);
        }

        return new Size(Math.Min(widest, availableSize.Width), tallest * count + Gap * (count - 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int count = 0;
        foreach (Control child in Children)
        {
            if (child.IsVisible)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return finalSize;
        }

        double width = finalSize.Width;
        double height = finalSize.Height;
        if (_stack)
        {
            height = Math.Max(0, (height - Gap * (count - 1)) / count);
        }
        else
        {
            width = Math.Max(0, (width - Gap * (count - 1)) / count);
        }

        // From one whole pixel to another: a cell of 95.3 is drawn 96 wide, and three of them would run out of the row.
        double scale = LayoutHelper.GetLayoutScale(this);
        double x = 0;
        double y = 0;
        foreach (Control child in Children)
        {
            if (child.IsVisible)
            {
                double left = LayoutHelper.RoundLayoutValue(x, scale);
                double right = LayoutHelper.RoundLayoutValue(x + width, scale);
                Rect bounds = new Rect(left, y, right - left, height);
                child.Arrange(bounds);
                if (_stack)
                {
                    y += height + Gap;
                }
                else
                {
                    x += width + Gap;
                }
            }
        }

        return finalSize;
    }
}

using Avalonia;
using Avalonia.Controls;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>A panel of no size that draws its children centred on its own place, for labels placed by their middle on a canvas.</summary>
public sealed class CenteredPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        Size infinite = new(double.PositiveInfinity, double.PositiveInfinity);
        foreach (Control child in Children)
        {
            child.Measure(infinite);
        }

        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (Control child in Children)
        {
            Size size = child.DesiredSize;
            Rect place = new(-size.Width / 2, -size.Height / 2, size.Width, size.Height);
            child.Arrange(place);
        }

        return finalSize;
    }
}

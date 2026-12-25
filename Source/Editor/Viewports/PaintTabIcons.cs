using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Straylight.Editor.Viewports;

/// <summary>The icon and the name of each of the Paint panel's categories, for its side rail.</summary>
public static class PaintTabIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<PaintTabType, Geometry>(FindIcon);

    public static IValueConverter Name { get; } = new FuncValueConverter<PaintTabType, string>(FindName);

    public static Geometry FindIcon(PaintTabType tab)
    {
        switch (tab)
        {
            case PaintTabType.Decal:
                return LucideIcons.Stamp;
            case PaintTabType.Layers:
                return LucideIcons.Layers;
            default:
                return LucideIcons.Brush;
        }
    }

    public static string FindName(PaintTabType tab)
    {
        return tab.ToString();
    }
}

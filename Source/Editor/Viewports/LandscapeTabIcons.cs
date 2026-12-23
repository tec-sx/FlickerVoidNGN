using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Straylight.Editor.Viewports;

/// <summary>The icon and the name of each of the Landscape panel's categories, for its side rail.</summary>
public static class LandscapeTabIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<LandscapeTabType, Geometry>(FindIcon);

    public static IValueConverter Name { get; } = new FuncValueConverter<LandscapeTabType, string>(FindName);

    public static Geometry FindIcon(LandscapeTabType tab)
    {
        switch (tab)
        {
            case LandscapeTabType.Layers:
                return LucideIcons.Layers;
            case LandscapeTabType.Ground:
                return LucideIcons.Mountain;
            default:
                return LucideIcons.Brush;
        }
    }

    public static string FindName(LandscapeTabType tab)
    {
        return tab.ToString();
    }
}

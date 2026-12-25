using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Straylight.Editor.Viewports;

/// <summary>The icon and the name of each of the Architect's Tool tab categories, for its side rail.</summary>
public static class ArchitectTabIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<ArchitectTabType, Geometry>(FindIcon);

    public static IValueConverter Name { get; } = new FuncValueConverter<ArchitectTabType, string>(FindName);

    public static Geometry FindIcon(ArchitectTabType tab)
    {
        switch (tab)
        {
            case ArchitectTabType.Selected:
                return LucideIcons.Select;
            case ArchitectTabType.Storey:
                return LucideIcons.Layers;
            default:
                return LucideIcons.Building;
        }
    }

    public static string FindName(ArchitectTabType tab)
    {
        switch (tab)
        {
            case ArchitectTabType.Selected:
                return "Selected";
            case ArchitectTabType.Storey:
                return "Storey";
            default:
                return "Tool";
        }
    }
}

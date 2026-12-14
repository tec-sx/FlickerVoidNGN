using Avalonia.Data.Converters;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The icon and name of each of the Character tab's categories on its rail (board 5).</summary>
public static class CharacterCategoryIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<CharacterCategory, Geometry>(Find);

    public static IValueConverter Name { get; } = new FuncValueConverter<CharacterCategory, string>(CharacterCategoryNames.Find);

    public static Geometry Find(CharacterCategory category)
    {
        switch (category)
        {
            case CharacterCategory.Ik:
                return LucideIcons.Where;
            case CharacterCategory.Jiggle:
                return LucideIcons.Wind;
            case CharacterCategory.Impulses:
                return LucideIcons.Zap;
            case CharacterCategory.Lods:
                return LucideIcons.Layers;
            case CharacterCategory.Skinning:
                return LucideIcons.Mixer;
            case CharacterCategory.Bounds:
                return LucideIcons.Fit;
            default:
                return LucideIcons.File;
        }
    }
}

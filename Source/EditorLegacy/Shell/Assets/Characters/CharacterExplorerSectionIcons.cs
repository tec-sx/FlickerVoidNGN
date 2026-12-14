using Avalonia.Data.Converters;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The icon of each of the character explorer's lists on its rail (board 1).</summary>
public static class CharacterExplorerSectionIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<CharacterExplorerSection, Geometry>(Find);

    public static Geometry Find(CharacterExplorerSection section)
    {
        switch (section)
        {
            case CharacterExplorerSection.Skeleton:
                return LucideIcons.Bone;
            case CharacterExplorerSection.Parts:
                return LucideIcons.Cube;
            default:
                return LucideIcons.Film;
        }
    }
}

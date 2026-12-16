using Avalonia.Data.Converters;
using Avalonia.Media;

using Straylight.Editor.Assets.Characters.Prototypes;
using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>The icon of each prototype kind: a person, a paw and a bird.</summary>
public static class CharacterKindIcons
{
    public static IValueConverter Icon { get; } = new FuncValueConverter<PrototypeKind, Geometry>(Find);

    public static Geometry Find(PrototypeKind kind)
    {
        switch (kind)
        {
            case PrototypeKind.Quadruped:
                return LucideIcons.Quadruped;
            case PrototypeKind.Volant:
                return LucideIcons.Volant;
            default:
                return LucideIcons.Person;
        }
    }
}

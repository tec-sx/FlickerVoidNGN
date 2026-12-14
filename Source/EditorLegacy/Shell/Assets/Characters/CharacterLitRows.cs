using Avalonia.Data.Converters;

using FlickerVoid.EditorLegacy.Core.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>Whether a Character tab row is lit: the light falling on its section names it.</summary>
public static class CharacterLitRows
{
    /// <summary>Takes the row's name and its section's light.</summary>
    public static FuncMultiValueConverter<object?, bool> Named { get; } = new(IsNamed);

    private static bool IsNamed(IEnumerable<object?> values)
    {
        object?[] given = [.. values];
        return given is [string name, CharacterLight light] && light.Names.Contains(name, StringComparer.Ordinal);
    }
}

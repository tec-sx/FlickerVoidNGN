using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A value the character sets differently from what it extends, which Reset gives back to it: parts · Coat.</summary>
public sealed partial class CharacterChangeRow(CharacterChange change, Action<CharacterChange> reset)
{
    public string Name { get; } = change.ToString();

    [RelayCommand]
    private void Reset() => reset(change);
}

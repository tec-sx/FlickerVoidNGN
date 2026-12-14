using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A joint and its share of a turn, such as of the look.</summary>
public sealed partial class CharacterShareRow(string joint, float share, Action<CharacterShareRow> changed) : ObservableObject
{
    public string Joint { get; } = joint;

    [ObservableProperty]
    public partial float Share { get; set; } = share;

    partial void OnShareChanged(float value) => changed(this);
}

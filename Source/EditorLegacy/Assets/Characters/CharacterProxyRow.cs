using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A proxy in the chosen jiggle chain's Collides with list: its name, its shape on its joint, and whether the chain collides with it.</summary>
public sealed partial class CharacterProxyRow(string name, string detail, bool ticked, Action<CharacterProxyRow> changed) : ObservableObject
{
    public string Name { get; } = name;

    public string Detail { get; } = detail;

    [ObservableProperty]
    public partial bool IsTicked { get; set; } = ticked;

    partial void OnIsTickedChanged(bool value) => changed(this);
}

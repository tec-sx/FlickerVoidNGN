using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A joint an impulse moves, in turn: its share of the push and how long after the first it comes, in milliseconds.</summary>
public sealed partial class CharacterImpulseJointRow(string joint, float weight, float delayMs, Action changed) : ObservableObject
{
    public string Joint { get; } = joint;

    [ObservableProperty]
    public partial float Weight { get; set; } = weight;

    [ObservableProperty]
    public partial float DelayMs { get; set; } = delayMs;

    partial void OnWeightChanged(float value) => changed();

    partial void OnDelayMsChanged(float value) => changed();
}

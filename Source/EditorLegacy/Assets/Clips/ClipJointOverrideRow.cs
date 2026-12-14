using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A joint whose compression tolerance is the preset's times its multiplier.</summary>
public sealed partial class ClipJointOverrideRow(string joint, float multiplier, Action<ClipJointOverrideRow> changed) : ObservableObject
{
    public string Joint { get; } = joint;

    [ObservableProperty]
    public partial float Multiplier { get; set; } = multiplier;

    partial void OnMultiplierChanged(float value) => changed(this);
}

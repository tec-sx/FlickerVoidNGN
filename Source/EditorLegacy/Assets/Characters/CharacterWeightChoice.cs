using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>One of the most weights a vertex may have, as a segment of the Skinning card: 1, 2, 4 or 8.</summary>
public sealed partial class CharacterWeightChoice(int weights) : ObservableObject
{
    public int Weights { get; } = weights;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}

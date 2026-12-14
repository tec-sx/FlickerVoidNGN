using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The Character tab's Skinning: how its skins blend their joints, the most weights a vertex has, and its parts.</summary>
public sealed partial class CharacterSkinningViewModel : ObservableObject
{
    private readonly CharacterDocument _document;

    public CharacterSkinningViewModel(CharacterDocument document)
    {
        _document = document;
        WeightChoices = [new(1), new(2), new(4), new(8)];
    }

    public static IReadOnlyList<SkinMethod> Methods { get; } = Enum.GetValues<SkinMethod>();

    public SkinMethod Method
    {
        get => _document.File.Skinning.Method;
        set
        {
            if (value == Method)
            {
                return;
            }

            _document.Edit(own => GetSkinning(own)["method"] = value.ToString());
        }
    }

    public int MaxWeights => _document.File.Skinning.MaxWeights;

    public IReadOnlyList<CharacterWeightChoice> WeightChoices { get; }

    public IReadOnlyList<CharacterPartRow> Parts { get; private set; } = [];

    /// <summary>Shows the file as it is now.</summary>
    public void Refresh()
    {
        foreach (CharacterWeightChoice choice in WeightChoices)
        {
            choice.IsChosen = choice.Weights == MaxWeights;
        }

        List<CharacterPartRow> parts = [];
        foreach ((string name, CharacterPart part) in _document.File.Parts)
        {
            parts.Add(new CharacterPartRow(name, part.Kind.ToString()));
        }

        Parts = parts;
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void ChooseMaxWeights(int weights)
    {
        if (weights == MaxWeights)
        {
            return;
        }

        _document.Edit(own => GetSkinning(own)["maxWeights"] = weights);
    }

    private static JsonObject GetSkinning(JsonObject own)
    {
        if (own["skinning"] is JsonObject skinning)
        {
            return skinning;
        }

        JsonObject added = [];
        own["skinning"] = added;
        return added;
    }
}

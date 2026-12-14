using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A part's mesh at a level of detail: simplified to a share of its triangles (Auto), or a file made by hand.</summary>
public sealed partial class CharacterLodMeshRow(string part, string file, float keepPercent, string handMade, Action<CharacterLodMeshRow> changed) : ObservableObject
{
    public string Part { get; } = part;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuto))]
    public partial string File { get; set; } = file;

    [ObservableProperty]
    public partial float KeepPercent { get; set; } = keepPercent;

    public bool IsAuto => File.Length == 0;

    /// <summary>Simplifies the part's mesh by the share kept.</summary>
    [RelayCommand]
    private void ChooseAuto() => File = "";

    /// <summary>Takes the level's mesh from a file made by hand, named after the part's mesh and the level until renamed.</summary>
    [RelayCommand]
    private void ChooseFile()
    {
        if (IsAuto)
        {
            File = handMade;
        }
    }

    partial void OnFileChanged(string value) => changed(this);

    partial void OnKeepPercentChanged(float value) => changed(this);
}

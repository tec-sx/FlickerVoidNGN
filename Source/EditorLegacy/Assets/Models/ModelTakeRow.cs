using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>A take in the import popup, kept in the model's rig with a clip written for it, or left out.</summary>
public sealed partial class ModelTakeRow(ModelTake take, Action changed) : ObservableObject
{
    public string Name => take.Name;

    public float Seconds => take.Seconds;

    public string Length { get; } = string.Create(CultureInfo.InvariantCulture, $"{take.Seconds:0.00} s");

    [ObservableProperty]
    public partial bool IsKept { get; set; } = true;

    partial void OnIsKeptChanged(bool value) => changed();
}

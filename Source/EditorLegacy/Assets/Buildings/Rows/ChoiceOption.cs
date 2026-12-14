using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlickerVoid.EditorLegacy.Assets.Buildings.Rows;

/// <summary>One option of a <see cref="ChoiceRow"/>, lit while chosen.</summary>
public sealed partial class ChoiceOption(string name, Action choose) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    /// <summary>Chooses the option and tells its toggle again that it is chosen, as a click on a lit toggle unlights it.</summary>
    [RelayCommand]
    private void Choose()
    {
        choose();
        OnPropertyChanged(nameof(IsChosen));
    }
}

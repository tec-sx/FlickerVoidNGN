using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Acts;

/// <summary>A point where hands meet as a row of the version's: its name and where it is.</summary>
public sealed class ActMeetRow : ObservableObject
{
    private readonly ActEditorViewModel _editor;

    public ActMeetRow(ActEditorViewModel editor, string name, string place, bool isChosen)
    {
        _editor = editor;
        Name = name;
        Place = place;
        IsChosen = isChosen;
        ChooseCommand = new RelayCommand(Choose);
    }

    public string Name { get; }

    public string Place { get; }

    public bool IsChosen { get; }

    public IRelayCommand ChooseCommand { get; }

    private void Choose()
    {
        _editor.ChooseMeet(Name);
    }
}

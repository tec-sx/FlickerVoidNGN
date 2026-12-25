using System;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Game;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Editor.Plants;

/// <summary>One of the habits a plant can start from, as a tile of the gallery.</summary>
public sealed class PlantHabitChoice : ObservableObject
{
    private readonly PlantEditorViewModel _editor;
    private bool _isChosen;
    private PlantPicture? _picture;

    public PlantHabitChoice(PlantEditorViewModel editor, PlantHabitType habit)
    {
        _editor = editor;
        Habit = habit;
        Name = habit.ToString();
        Action choose = Choose;
        ChooseCommand = new RelayCommand(choose);
    }

    public PlantHabitType Habit { get; }

    public string Name { get; }

    public IRelayCommand ChooseCommand { get; }

    public bool IsChosen
    {
        get { return _isChosen; }
        internal set { SetProperty(ref _isChosen, value); }
    }

    public PlantPicture? Picture
    {
        get { return _picture; }
        internal set { SetProperty(ref _picture, value); }
    }

    private void Choose()
    {
        _editor.Start(Habit);
        // The tile stays as the plant is, pressed again or not.
        OnPropertyChanged(nameof(IsChosen));
    }
}

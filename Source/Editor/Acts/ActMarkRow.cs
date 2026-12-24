using Avalonia.Media;

using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Acts;

/// <summary>A role's mark in the version shown, as a row of the table of them: how far to the right of the spot and ahead, the way they face, and the limb it is fitted to.</summary>
public sealed class ActMarkRow
{
    public ActMarkRow(string name, IBrush brush, string right, string ahead, string facing, string fit, bool isChosen, IRelayCommand choose)
    {
        Name = name;
        Brush = brush;
        Right = right;
        Ahead = ahead;
        Facing = facing;
        Fit = fit;
        IsChosen = isChosen;
        ChooseCommand = choose;
    }

    public string Name { get; }

    public IBrush Brush { get; }

    public string Right { get; }

    public string Ahead { get; }

    public string Facing { get; }

    public string Fit { get; }

    public bool IsChosen { get; }

    public IRelayCommand ChooseCommand { get; }
}

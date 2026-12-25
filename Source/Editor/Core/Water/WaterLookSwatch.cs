using System;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Editor.Core.Water;

/// <summary>One look of water to choose, by its picture and its file's name.</summary>
public sealed partial class WaterLookSwatch : ObservableObject
{
    private readonly Action<string> _choose;

    public WaterLookSwatch(Action<string> choose, WaterLook look, bool isChosen)
    {
        _choose = choose;
        Look = look;
        string file = System.IO.Path.GetFileNameWithoutExtension(look.Path);
        Name = DisplayNames.FromIdentifier(file);
        IsChosen = isChosen;
    }

    /// <summary>What its picture is painted from.</summary>
    public WaterLook Look { get; }

    public string Path
    {
        get { return Look.Path; }
    }

    public string Name { get; }

    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    [RelayCommand]
    public void Choose()
    {
        _choose(Look.Path);
    }
}

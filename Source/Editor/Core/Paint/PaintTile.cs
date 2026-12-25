using System;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>A material as a tile of a palette: a picture of it laid, its name, and the number of its layer on what is selected.</summary>
public sealed class PaintTile : ObservableObject
{
    private readonly PaintPalette _palette;
    private int _number;
    private bool _isChosen;
    private TilePicture? _picture;

    public PaintTile(PaintPalette palette, string material)
    {
        _palette = palette;
        Material = material;
        Name = Path.GetFileNameWithoutExtension(material);
        Action choose = Choose;
        ChooseCommand = new RelayCommand(choose);
    }

    /// <summary>The material's file; empty for a layer without one.</summary>
    public string Material { get; }

    public string Name { get; }

    public IRelayCommand ChooseCommand { get; }

    /// <summary>The number whose key takes it; 0 for a material that is no layer of what is selected.</summary>
    public int Number
    {
        get { return _number; }
        internal set
        {
            if (SetProperty(ref _number, value))
            {
                OnPropertyChanged(nameof(HasNumber));
            }
        }
    }

    public bool HasNumber
    {
        get { return _number > 0; }
    }

    /// <summary>Whether it is the one in hand.</summary>
    public bool IsChosen
    {
        get { return _isChosen; }
        internal set { SetProperty(ref _isChosen, value); }
    }

    /// <summary>What it looks like laid; null until it is drawn, and for a file that can't be read.</summary>
    public TilePicture? Picture
    {
        get { return _picture; }
        internal set { SetProperty(ref _picture, value); }
    }

    /// <summary>Whether its picture is of its material as that is now.</summary>
    internal bool IsDrawn { get; set; }

    /// <summary>The material it is shown on; empty for the picture's own plaster.</summary>
    internal string Under { get; set; } = string.Empty;

    private void Choose()
    {
        _palette.Material = Material;
    }
}

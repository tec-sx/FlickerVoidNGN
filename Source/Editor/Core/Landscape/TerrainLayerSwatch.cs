using System;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One of the ground's layers as a tile to choose: its number, name and mean colour.</summary>
public sealed class TerrainLayerSwatch
{
    private readonly TerrainToolSettings _settings;

    public TerrainLayerSwatch(TerrainToolSettings settings, int number, string name, Vector3 color, bool isChosen)
    {
        _settings = settings;
        Number = number;
        Name = name;
        Color = ColorFieldViewModel.ToSrgb(color);
        IsChosen = isChosen;
        Action choose = Choose;
        ChooseCommand = new RelayCommand(choose);
    }

    public int Number { get; }

    public string Name { get; }

    /// <summary>Its mean colour as a screen shows it.</summary>
    public Vector3 Color { get; }

    public bool IsChosen { get; }

    public IRelayCommand ChooseCommand { get; }

    /// <summary>Its name and the key that takes it, for the tooltip.</summary>
    public string Tip
    {
        get
        {
            if (Number < 9)
            {
                return Name + " (" + (Number + 1) + ")";
            }

            return Name;
        }
    }

    private void Choose()
    {
        _settings.Layer = Number;
        _settings.RefreshLayers();
    }
}

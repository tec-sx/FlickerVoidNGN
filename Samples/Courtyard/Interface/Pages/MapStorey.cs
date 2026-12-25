using System.ComponentModel;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A layer of the map, as a storey at the page's top left: its picture, name and number, whether shown and whether the player is on it.</summary>
public sealed class MapStorey : Model
{
    private static readonly PropertyChangedEventArgs ChosenChanged = new PropertyChangedEventArgs(nameof(IsChosen));
    private static readonly PropertyChangedEventArgs HereChanged = new PropertyChangedEventArgs(nameof(IsHere));

    private readonly MapContent _page;
    private bool _chosen;
    private bool _here;

    public MapStorey(MapContent page, int index, string number, string name, string? picture)
    {
        _page = page;
        Index = index;
        Number = number;
        Name = name;
        Picture = picture;
    }

    public int Index { get; }

    public string Number { get; }

    public string Name { get; }

    /// <summary>The picture's path, or null for a layer drawn with none.</summary>
    public string? Picture { get; }

    public bool IsChosen
    {
        get
        {
            return _chosen;
        }

        set
        {
            if (value && !_chosen)
            {
                _page.ShowStorey(Index);
            }
        }
    }

    public bool IsHere
    {
        get
        {
            return _here;
        }
    }

    internal void SetChosen(bool chosen)
    {
        Set(ref _chosen, chosen, ChosenChanged);
    }

    internal void SetHere(bool here)
    {
        Set(ref _here, here, HereChanged);
    }
}

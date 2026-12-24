using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A layer of the map, as a storey at the page's top left: its picture, name and number, whether it shows and whether the player is on it.</summary>
public sealed partial class MapStorey : ViewModel
{
    private bool _isChosen;

    public MapStorey(int index, LocalizedText name, string picture, bool isHere)
    {
        Index = index;
        Name = name;
        Picture = picture;
        IsHere = isHere;
    }

    public int Index { get; }

    public int Number
    {
        get
        {
            return Index + 1;
        }
    }

    public LocalizedText Name { get; }

    /// <summary>The picture's path among the views' files, or empty for a layer drawn with none.</summary>
    public string Picture { get; }

    public bool IsHere { get; }

    public bool IsChosen
    {
        get
        {
            return _isChosen;
        }

        internal set
        {
            Set(ref _isChosen, value);
        }
    }
}

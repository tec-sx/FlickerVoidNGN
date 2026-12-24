using Straylight.Framework.Elements.Models;
using Straylight.Framework.Entities;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A marker on the MAP page: where it is on the plan, its name, whether it is the waypoint and whether it is chosen.</summary>
public sealed partial class MapPin : ViewModel
{
    private bool _isTracked;
    private bool _isChosen;

    public MapPin(Entity marker, float x, float y, LocalizedText name, bool isTracked)
    {
        Marker = marker;
        X = x;
        Y = y;
        Name = name;
        _isTracked = isTracked;
    }

    public Entity Marker { get; }

    public float X { get; }

    public float Y { get; }

    public LocalizedText Name { get; }

    public bool IsTracked
    {
        get
        {
            return _isTracked;
        }

        internal set
        {
            Set(ref _isTracked, value);
        }
    }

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

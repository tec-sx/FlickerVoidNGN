using System.ComponentModel;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A marker on the MAP page: where it is on the plan, its kind and name, whether tracked and whether chosen; a click chooses it.</summary>
public sealed class MapPin : Model
{
    public const string PlaceKind = "Place";

    private static readonly PropertyChangedEventArgs TrackedChanged = new PropertyChangedEventArgs(nameof(IsTracked));
    private static readonly PropertyChangedEventArgs ChosenChanged = new PropertyChangedEventArgs(nameof(IsChosen));

    private bool _tracked;
    private readonly string _kind = PlaceKind;
    private bool _chosen;

    public MapPin(MapContent map, Entity marker, float x, float y, string name, bool tracked)
    {
        Map = map;
        Marker = marker;
        X = x;
        Y = y;
        Name = name;
        _tracked = tracked;
        TrackCommand = new UICommand(Choose);
    }

    public MapContent Map { get; }

    public Entity Marker { get; }

    public float X { get; }

    public float Y { get; }

    public string Name { get; }

    public string Kind
    {
        get
        {
            return _kind;
        }
    }

    public bool ShowsName
    {
        get
        {
            return Name.Length > 0;
        }
    }

    public bool IsTracked
    {
        get
        {
            return _tracked;
        }
    }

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
                Map.Choose(this);
            }
        }
    }

    public UICommand TrackCommand { get; }

    internal void SetTracked(bool tracked)
    {
        Set(ref _tracked, tracked, TrackedChanged);
    }

    internal void SetChosen(bool chosen)
    {
        Set(ref _chosen, chosen, ChosenChanged);
    }

    private void Choose()
    {
        Map.Choose(this);
    }
}

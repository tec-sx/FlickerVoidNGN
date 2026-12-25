using System.ComponentModel;
using Straylight.Framework.Texts;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>A place on the compass strip: a letter of the four ways, a marker or the waypoint, at its X, or nothing shown.</summary>
public sealed class CompassSlot : Model
{
    private static readonly PropertyChangedEventArgs XChanged = new PropertyChangedEventArgs(nameof(X));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));
    private static readonly PropertyChangedEventArgs TrackedChanged = new PropertyChangedEventArgs(nameof(IsTracked));
    private static readonly PropertyChangedEventArgs PlaceChanged = new PropertyChangedEventArgs(nameof(IsPlace));

    private float _x;
    private bool _shown;
    private bool _tracked;
    private bool _place;

    public CompassSlot(LocalizedText letter)
    {
        Letter = letter;
    }

    /// <summary>The way's letter (N, E, S, W); empty for a marker.</summary>
    public LocalizedText Letter { get; }

    public float X
    {
        get
        {
            return _x;
        }
    }

    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    public bool IsTracked
    {
        get
        {
            return _tracked;
        }
    }

    public bool IsPlace
    {
        get
        {
            return _place;
        }
    }

    internal void Show(float x, bool tracked)
    {
        Set(ref _x, x, XChanged);
        Set(ref _tracked, tracked, TrackedChanged);
        Set(ref _place, !tracked && Letter.IsEmpty, PlaceChanged);
        Set(ref _shown, true, ShownChanged);
    }

    internal void Hide()
    {
        Set(ref _shown, false, ShownChanged);
    }
}

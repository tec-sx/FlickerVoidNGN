using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>A place on the compass strip: a letter of the four ways, a marker or the waypoint, at its X, or nothing shown.</summary>
public sealed partial class CompassSlot : ViewModel
{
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
        Set(ref _x, x);
        Set(ref _tracked, tracked);
        Set(ref _place, !tracked && Letter.IsEmpty);
        Set(ref _shown, true);
    }

    internal void Hide()
    {
        Set(ref _shown, false);
    }
}

using System.ComponentModel;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>A marker on the minimap: its offset from the middle, whether it is the waypoint, or nothing shown.</summary>
public sealed class MinimapDot : Model
{
    private static readonly PropertyChangedEventArgs XChanged = new PropertyChangedEventArgs(nameof(X));
    private static readonly PropertyChangedEventArgs YChanged = new PropertyChangedEventArgs(nameof(Y));
    private static readonly PropertyChangedEventArgs TrackedChanged = new PropertyChangedEventArgs(nameof(IsTracked));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));

    private float _x;
    private float _y;
    private bool _tracked;
    private bool _shown;

    public float X
    {
        get
        {
            return _x;
        }
    }

    public float Y
    {
        get
        {
            return _y;
        }
    }

    public bool IsTracked
    {
        get
        {
            return _tracked;
        }
    }

    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    internal void Show(float x, float y, bool tracked)
    {
        Set(ref _x, x, XChanged);
        Set(ref _y, y, YChanged);
        Set(ref _tracked, tracked, TrackedChanged);
        Set(ref _shown, true, ShownChanged);
    }

    internal void Hide()
    {
        Set(ref _shown, false, ShownChanged);
    }
}

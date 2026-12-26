using Straylight.Framework.Elements.Models;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>A marker on the minimap: its offset from the middle, whether it is the waypoint, or nothing shown.</summary>
public sealed partial class MinimapDot : ViewModel
{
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
        Set(ref _x, x);
        Set(ref _y, y);
        Set(ref _tracked, tracked);
        Set(ref _shown, true);
    }

    internal void Hide()
    {
        Set(ref _shown, false);
    }
}

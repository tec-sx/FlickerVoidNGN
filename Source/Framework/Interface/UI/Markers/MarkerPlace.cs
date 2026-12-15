using System.Numerics;

namespace Straylight.Framework.Interface.UI.Markers;

/// <summary>Where a marker was placed by the last update, which a kit reads to turn an arrow the way its thing lies.</summary>
public struct MarkerPlace
{
    /// <summary>Its point on the screen in units of the layout, held inside the edge when it is kept on screen.</summary>
    public Vector2 Position;

    /// <summary>The way from the screen's middle to where its thing is seen, of length one; zero at the middle.</summary>
    public Vector2 Direction;

    /// <summary>Whether its thing is seen on the screen: in front of the camera and inside the screen.</summary>
    public bool IsSeen;

    /// <summary>Whether its view shows: it is seen, or kept on screen while a camera is shown.</summary>
    public bool IsShown;
}

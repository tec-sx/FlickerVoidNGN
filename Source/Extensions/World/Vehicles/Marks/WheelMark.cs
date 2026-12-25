using System.Numerics;

namespace Straylight.Extensions.Vehicles.Marks;

/// <summary>The mark a wheel is leaving: where its last piece begins, the way that runs, and how many it has.</summary>
internal struct WheelMark
{
    public bool IsLaid;
    public Vector3 From;
    public Vector3 Way;
    public int Count;

    /// <summary>The number of the last piece among all that lie about, once there is one.</summary>
    public int Piece;

    /// <summary>Whether that one is as long as it gets, and the next begins another.</summary>
    public bool IsDone;
}

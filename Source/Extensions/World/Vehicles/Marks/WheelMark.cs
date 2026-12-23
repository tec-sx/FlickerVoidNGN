using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Marks;

/// <summary>The mark a wheel is leaving: where its last piece begins, the way that runs, and how many it has.</summary>
internal struct WheelMark
{
    public bool IsLaid;
    public Vector3 From;
    public Vector3 Way;
    public int Count;

    /// <summary>The piece that grows; none until the wheel slid far enough for one.</summary>
    public Entity Piece;
}

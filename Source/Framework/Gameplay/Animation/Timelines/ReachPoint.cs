using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// Where a thing is reached from, in its own space: the point a hand touches, how far above and below it may be touched as well,
/// the way its face points (flat; zero for any side) and whether it is used from both sides, an exact spot to stand on, and the
/// ground a swinging leaf sweeps (its hinge's foot and its width).
/// </summary>
public struct ReachPoint
{
    public Vector3 Point;

    public float Span;

    public Vector3 Face;

    public bool TwoSided;

    public bool HasStand;

    public Vector3 Stand;

    public bool HasSweep;

    public Vector3 Pivot;

    public float Radius;

    /// <summary>Whether the leaf sweeps the side its face points to, or the side behind.</summary>
    public bool SweepsFront;
}

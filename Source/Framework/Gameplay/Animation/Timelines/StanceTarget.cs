using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// What a stance reads of what it reaches, in the world: the point, how far above and below it may be touched as well, the way its
/// face points (flat; zero for none) and whether it is used from both sides, an exact spot to stand on, and the ground its leaf sweeps.
/// </summary>
public struct StanceTarget
{
    public Vector3 Reach;

    public float Span;

    public Vector3 Face;

    public bool TwoSided;

    public bool HasStand;

    public Vector3 Stand;

    public bool HasSweep;

    /// <summary>The foot of the swinging leaf's hinge.</summary>
    public Vector3 Pivot;

    public float Radius;

    /// <summary>Whether the leaf sweeps the side its face points to, or the side behind.</summary>
    public bool SweepsFront;
}

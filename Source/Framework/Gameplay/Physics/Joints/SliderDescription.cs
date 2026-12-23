using System.Numerics;

namespace Straylight.Framework.Physics.Joints;

/// <summary>A slider: the axis in the body's own space, and how far it slides either way from where it was made, in metres. The motor pushes with at most <see cref="MaxForce"/>.</summary>
public struct SliderDescription
{
    public Vector3 Axis;
    public float Min;
    public float Max;
    public float MaxForce;

    /// <summary>No motor holds it: it slides by itself, slowed by <see cref="Friction"/> newtons.</summary>
    public bool IsFree;
    public float Friction;
}

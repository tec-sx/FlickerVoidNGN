using System.Numerics;

namespace Straylight.Framework.Gameplay.Physics.Joints;

/// <summary>A slider: the axis in the body's own space, and how far it slides either way from where it was made, in metres. The motor pushes with at most <see cref="MaxForce"/>.</summary>
public struct SliderDescription
{
    public Vector3 Axis;
    public float Min;
    public float Max;
    public float MaxForce;
}

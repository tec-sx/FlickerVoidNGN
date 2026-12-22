using System.Numerics;

namespace Straylight.Framework.Gameplay.Physics.Joints;

/// <summary>
/// A hinge: the point and the axis in the body's own space, and how far it turns either way from where it was made, in radians
/// (at most pi). The motor turns it with at most <see cref="MaxTorque"/>.
/// </summary>
public struct HingeDescription
{
    public Vector3 Point;
    public Vector3 Axis;
    public float Min;
    public float Max;
    public float MaxTorque;
}

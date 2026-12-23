using System.Numerics;

namespace Straylight.Framework.Physics.Joints;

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

    /// <summary>No motor holds it: it swings and turns by itself, slowed by <see cref="Friction"/>.</summary>
    public bool IsFree;

    /// <summary>The torque, in newton metres, a free hinge resists turning with.</summary>
    public float Friction;

    /// <summary>How fast, in swings a second, a free hinge is pulled back to where it was made; 0 is not.</summary>
    public float Frequency;
}

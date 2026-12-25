using System.Numerics;

namespace Straylight.Framework.Physics.Wheels;

/// <summary>One wheel of a body on wheels, as it stands at rest; angles in radians, torques in newton metres.</summary>
public struct WheelDescription
{
    /// <summary>The wheel's middle at rest, in the body's space.</summary>
    public Vector3 Position;

    public float Radius;
    public float Width;

    /// <summary>How far it moves up from rest before it stops, in metres.</summary>
    public float Travel;

    /// <summary>How often a second its spring would bounce the share of the mass it carries.</summary>
    public float Frequency;

    /// <summary>1 stops that bounce at once.</summary>
    public float Damping;

    /// <summary>How far it turns at full lock; 0 does not steer.</summary>
    public float SteerAngle;

    public float BrakeTorque;
    public float HandBrakeTorque;

    /// <summary>How far its suspension is leaned back, as a motorcycle's fork.</summary>
    public float Caster;

    /// <summary>Kilograms times square metres about its axle.</summary>
    public float Inertia;

    public bool Driven;
}

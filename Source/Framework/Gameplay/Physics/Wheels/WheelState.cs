using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Physics.Wheels;

/// <summary>What a wheel does after the last step: where to draw it, what it stands on and how it slides.</summary>
public struct WheelState
{
    /// <summary>Its middle, in the body's space.</summary>
    public Vector3 Position;

    /// <summary>Steered and rolled, in the body's space; its axle is X.</summary>
    public Quaternion Rotation;

    /// <summary>Radians a second about its axle, more than 0 rolling forward.</summary>
    public float SpinSpeed;

    public bool HasContact;

    /// <summary>What it stands on; none in the air.</summary>
    public Entity Ground;

    public Vector3 ContactPoint;
    public Vector3 ContactNormal;

    /// <summary>What it carries, in newtons.</summary>
    public float Load;

    /// <summary>Metres a second its tread slides along its way: more than 0 spinning, less than 0 locked.</summary>
    public float SlipAlong;

    /// <summary>Metres a second it slides sideways.</summary>
    public float SlipAcross;
}

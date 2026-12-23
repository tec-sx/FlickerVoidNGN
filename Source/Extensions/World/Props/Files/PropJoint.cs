using System.Numerics;

namespace Straylight.Extensions.Props.Files;

/// <summary>How a part turns or slides, in the prop's space; angles are in radians and where it is drawn is 0.</summary>
public struct PropJoint
{
    public PropJointType Type;
    public PropDriveType Drive;
    public Vector3 Point;
    public Vector3 Axis;
    public float Min;
    public float Max;

    /// <summary>Where a toggle stands open, and how fast it goes there, in radians or metres a second.</summary>
    public float Open;
    public float Speed;

    /// <summary>What a free part resists with, in newton metres or newtons; less than 0 follows from its weight.</summary>
    public float Friction;

    /// <summary>How many times a second a free hinge would swing back to where it was drawn; 0 for one that is not pulled.</summary>
    public float Spring;

    /// <summary>The number in the file of the part it follows; -1 for none.</summary>
    public int Leader;
}

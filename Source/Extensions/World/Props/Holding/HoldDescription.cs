using System.Numerics;

namespace Straylight.Extensions.Props.Holding;

/// <summary>How somebody holds a prop.</summary>
public struct HoldDescription
{
    public HoldModeType Mode;

    /// <summary>The point of the prop that is brought to the target, in its space.</summary>
    public Vector3 Grip;

    /// <summary>In newtons: what the holder can pull with. A thing heavier than that is not lifted.</summary>
    public float MaxForce;
    public float MaxSpeed;

    /// <summary>In metres: kept so far from its target for a quarter of a second and coming no nearer, it is let go.</summary>
    public float Slack;

    public static HoldDescription Default()
    {
        HoldDescription description = new HoldDescription();
        description.MaxForce = 600;
        description.MaxSpeed = 4;
        description.Slack = 0.6f;
        return description;
    }
}

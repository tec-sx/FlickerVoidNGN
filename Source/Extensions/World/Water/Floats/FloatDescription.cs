using System.Numerics;

namespace Straylight.Extensions.Water.Floats;

/// <summary>How a body floats.</summary>
public struct FloatDescription
{
    /// <summary>1 hangs in the water, more rides higher: 1.4 has seven tenths of it under.</summary>
    public float Buoyancy;

    public float LinearDrag;
    public float AngularDrag;

    /// <summary>How much bow wave, wake and foam its moving makes: 0 none, 1 as much as its speed.</summary>
    public float Wake;

    /// <summary>Half of its waterline's box in its own space; zero takes the shape's.</summary>
    public Vector3 Extent;

    public static FloatDescription Default()
    {
        FloatDescription description = new FloatDescription();
        description.Buoyancy = 1.4f;
        description.LinearDrag = 0.5f;
        description.AngularDrag = 0.05f;
        description.Wake = 1;
        return description;
    }
}

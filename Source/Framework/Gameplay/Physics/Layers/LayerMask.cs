namespace Straylight.Framework.Physics.Layers;

/// <summary>Which layers a trace sees: one bit a layer.</summary>
public readonly struct LayerMask
{
    public static readonly LayerMask All = new LayerMask(0x1F);

    /// <summary>What is pointed at, stood on and bumped into, loose things too: all but debris.</summary>
    public static readonly LayerMask Solids = All.Without(PhysicsLayerType.Debris);

    public readonly uint Bits;

    public LayerMask(uint bits)
    {
        Bits = bits;
    }

    public static LayerMask Of(PhysicsLayerType layer)
    {
        return new LayerMask(1u << (int)layer);
    }

    public LayerMask With(PhysicsLayerType layer)
    {
        return new LayerMask(Bits | (1u << (int)layer));
    }

    public LayerMask Without(PhysicsLayerType layer)
    {
        return new LayerMask(Bits & ~(1u << (int)layer));
    }

    public bool Has(PhysicsLayerType layer)
    {
        return (Bits & (1u << (int)layer)) != 0;
    }
}

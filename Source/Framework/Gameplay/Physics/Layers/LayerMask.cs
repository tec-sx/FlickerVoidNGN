namespace Straylight.Framework.Gameplay.Physics.Layers;

/// <summary>Which layers a trace sees: one bit a layer.</summary>
public readonly struct LayerMask
{
    public static readonly LayerMask All = new LayerMask(0xF);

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

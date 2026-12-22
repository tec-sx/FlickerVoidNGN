using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Gameplay.Physics.Layers;

/// <summary>Lets a query see the layers of a <see cref="LayerMask"/>; one is kept and its bits set before each query.</summary>
internal sealed class LayerMaskFilter : Jolt.ObjectLayerFilter
{
    public uint Bits;

    protected override bool ShouldCollide(Jolt.ObjectLayer layer)
    {
        return (Bits & (1u << (int)layer.Value)) != 0;
    }
}

using System.Numerics;

using FlickerVoid.EngineLegacy.Interaction.Interactables;

namespace FlickerVoid.EngineLegacy.Interaction.Tests.Interactables;

/// <summary>Describes a hinged leaf, by default 0.9 m wide along +X from a hinge at the origin, 2 m high, without a handle, opening 90 degrees about +Y.</summary>
internal sealed class DoorUseTestsBuilder
{
    private Vector3 _hinge = Vector3.Zero;
    private Vector3 _free = new(0.9f, 0, 0);
    private float _height = 2;
    private Vector3? _handle;
    private float _open = 90;

    public UsePoint Use { get; private set; }

    public UseSweep Sweep { get; private set; }

    public DoorUseTestsBuilder WithLeaf(Vector3 hinge, Vector3 free, float height)
    {
        _hinge = hinge;
        _free = free;
        _height = height;
        return this;
    }

    public DoorUseTestsBuilder WithHandle(Vector3 handle)
    {
        _handle = handle;
        return this;
    }

    public DoorUseTestsBuilder Opening(float degrees)
    {
        _open = degrees;
        return this;
    }

    public DoorUseTestsBuilder Build()
    {
        DoorUse.Describe(_hinge, _free, _height, _handle, _open, out UsePoint use, out UseSweep sweep);
        Use = use;
        Sweep = sweep;
        return this;
    }
}

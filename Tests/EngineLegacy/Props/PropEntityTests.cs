using Arch.Core;

using FlickerVoid.EngineLegacy.Interaction.Interactables;

using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Physics.Colliders;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Props.Tests;

public sealed class PropEntityTests : IDisposable
{
    private readonly PropEntityTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void SpawnsEachPartWithItsMeshAndExactCollisionAndTheDoorSwinging()
    {
        _builder.Write(PropFileTestsBuilder.WithDoor());

        Entity box = _builder.Place();

        World world = _builder.World;
        Entity first = _builder.Parts.Find(box, "part.1");
        world.Get<MeshRenderer>(first).Mesh.Should().Be("Props/Box.fvprop#part.1");
        world.Get<StaticBody>(first).Collider.Should().BeOfType<TriangleCollider>();
        _builder.Physics.HasBody(first).Should().BeTrue();
        Entity door = _builder.Parts.Find(box, "door.1");
        world.Get<RigidBody>(door).Kinematic.Should().BeTrue();
        world.Has<Toggle>(door).Should().BeTrue();
        _builder.Parts.FindAll(box).Should().HaveCount(3);
    }

    [Fact]
    public void AHingedDoorIsADoorWithASweep()
    {
        _builder.Write(PropFileTestsBuilder.WithDoor());

        Entity box = _builder.Place();

        Entity door = _builder.Parts.Find(box, "door.1");
        UsePoint use = _builder.World.Get<UsePoint>(door);
        UseSweep sweep = _builder.World.Get<UseSweep>(door);
        use.Kind.Should().Be(InteractableKinds.Door);
        use.TwoSided.Should().BeTrue();
        use.Face.Length().Should().BeApproximately(1, 1e-4f);
        sweep.Radius.Should().BeApproximately(0.45f, 1e-3f, "the leaf is hinged at its middle, half its width from either edge");
        sweep.Front.Should().BeTrue("its joint opens to a positive angle about +Y");
    }

    [Fact]
    public void ASavedFileBringsThePlacedPropInLine()
    {
        _builder.Write(PropFileTestsBuilder.WithDoor());
        Entity box = _builder.Place();
        PropFile changed = PropFile.Create();
        changed.AddBox(System.Numerics.Vector3.One, System.Numerics.Vector3.UnitX);

        _builder.Write(changed);
        _builder.Game.Tick(_builder.Game.Loop.FixedStep);

        _builder.Parts.FindAll(box).Should().HaveCount(2);
    }
}

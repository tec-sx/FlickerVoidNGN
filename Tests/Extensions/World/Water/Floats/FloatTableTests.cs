using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Water.Floats.Tests;

public sealed class FloatTableTests : IDisposable
{
    private readonly Water.Tests.WaterTableTestsBuilder _builder = new Water.Tests.WaterTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ACrateDroppedInComesToRestAtItsWaterlineAndSleeps()
    {
        Entity crate = DropCrate(1.5f, 2);

        _builder.Run(1200);

        FloatTable floats = _builder.Extension.Floats;
        floats.IsAfloat(crate).Should().BeTrue();
        floats.GetSubmerged(crate).Should().BeApproximately(0.5f, 0.12f, "at twice what it weighs half of it is under");
        _builder.Game.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(0, 0.15f);
    }

    [Fact]
    public void ABodyThatDoesNotFloatSinksToTheBed()
    {
        _builder.Build();
        AddPool();
        Entity stone = _builder.AddCrate(new Vector3(0, 1, 0), new Vector3(0.4f, 0.4f, 0.4f), 200);

        _builder.Run(300);

        _builder.Game.Transforms.GetWorldPosition(stone).Y.Should().BeApproximately(-2.6f, 0.05f);
    }

    [Fact]
    public void ACrateOnTheShoreIsNotAfloat()
    {
        _builder.Build();
        AddPool();
        _builder.AddFloor(new Vector3(30, 0.5f, 0), new Vector3(4, 0.5f, 4));
        Entity crate = _builder.AddCrate(new Vector3(30, 1, 0), new Vector3(0.4f, 0.4f, 0.4f), 100);
        FloatDescription description = FloatDescription.Default();
        _builder.Extension.Floats.Add(crate, in description);

        _builder.Run(60);

        _builder.Extension.Floats.IsAfloat(crate).Should().BeFalse();
        _builder.Game.Physics.Fluids.Has(crate).Should().BeFalse();
    }

    [Fact]
    public void ARiverCarriesWhatFloatsInIt()
    {
        _builder.Build();
        _builder.AddRiver(Water.Tests.WaterTableTestsBuilder.Point(0, 0, -20, 6, 2, 1.2f), Water.Tests.WaterTableTestsBuilder.Point(0, 0, 20, 6, 2, 1.2f));
        Entity crate = _builder.AddCrate(new Vector3(0, 0.2f, -12), new Vector3(0.4f, 0.4f, 0.4f), 200);
        FloatDescription description = FloatDescription.Default();
        _builder.Extension.Floats.Add(crate, in description);

        _builder.Run(480);

        _builder.Game.Transforms.GetWorldPosition(crate).Z.Should().BeGreaterThan(-8, "eight seconds down a river of a metre a second");
    }

    [Fact]
    public void ASleepingFloatIsWokenByALevelThatMovesUnderIt()
    {
        Entity crate = DropCrate(0.1f, 2);
        Entity lake = _builder.Waters.GetEntity(0);
        _builder.Run(30);
        _builder.Game.Physics.SetVelocity(crate, Vector3.Zero);

        _builder.Waters.SetLevel(lake, 1);
        _builder.Run(600);

        _builder.Game.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(1, 0.2f);
    }

    [Fact]
    public void FloatingAllocatesNothing()
    {
        Entity crate = DropCrate(1, 2);
        _builder.Run(120);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++)
        {
            _builder.Extension.Floats.Update(Water.Tests.WaterTableTestsBuilder.FrameSeconds);
            _builder.Waters.Present(Water.Tests.WaterTableTestsBuilder.FrameSeconds);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        allocated.Should().Be(0);
        _builder.Game.Physics.IsAwake(crate).Should().BeTrue("else nothing was measured");
    }

    [Fact]
    public void AnOwnedFloatIsNotTheScenes()
    {
        _builder.Build();
        Entity hull = _builder.AddCrate(Vector3.Zero, Vector3.One, 100);
        FloatDescription description = FloatDescription.Default();
        FloatTable floats = _builder.Extension.Floats;

        floats.AddOwned(hull, in description);

        floats.Has(hull).Should().BeTrue();
        floats.IsOwned(hull).Should().BeTrue();
        floats.Remove(hull);
        floats.Has(hull).Should().BeFalse();
    }

    private Entity DropCrate(float height, float buoyancy)
    {
        _builder.Build();
        AddPool();
        Entity crate = _builder.AddCrate(new Vector3(0, height, 0), new Vector3(0.6f, 0.3f, 0.6f), 200);
        FloatDescription description = FloatDescription.Default();
        description.Buoyancy = buoyancy;
        _builder.Extension.Floats.Add(crate, in description);
        return crate;
    }

    private void AddPool()
    {
        _builder.AddFloor(new Vector3(0, -3, 0), new Vector3(20, 0.5f, 20));
        _builder.AddLake(Vector3.Zero, 12);
    }
}

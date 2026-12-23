using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Fluids;

namespace Straylight.Framework.Physics.Tests.Fluids;

/// <summary>Bodies pushed up and dragged along by the fluid they stand in.</summary>
public sealed class FluidTableTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void ABoxTwiceAsLightAsTheFluidRestsHalfUnderAtAnyFrameRate(int framesASecond)
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        builder.Build();
        Entity box = builder.Box(new Vector3(0, 0.6f, 0));
        builder.Lay(box, 2, Vector3.Zero);

        builder.Run(10, 1f / framesASecond);

        builder.World.Transforms.GetWorldPosition(box).Y.Should().BeApproximately(0, 0.02f);
        builder.Physics.IsAwake(box).Should().BeFalse();
    }

    [Fact]
    public void ABoxAsHeavyAsTheFluidNeitherRisesNorSinks()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        builder.Build();
        Entity box = builder.Box(new Vector3(0, -3, 0));
        builder.Lay(box, 1, Vector3.Zero);

        builder.Run(3, 1f / 60);

        builder.World.Transforms.GetWorldPosition(box).Y.Should().BeApproximately(-3, 0.02f);
    }

    [Fact]
    public void ABoxEndsUpMovingWithTheFluid()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        builder.Build();
        Entity box = builder.Box(Vector3.Zero);
        builder.Lay(box, 2, new Vector3(1.5f, 0, 0));

        builder.Run(40, 1f / 60);

        builder.Physics.GetVelocity(box).X.Should().BeInRange(1.2f, 1.55f);
        builder.Physics.IsAwake(box).Should().BeTrue();
    }

    [Fact]
    public void OneAsleepStaysAsleepUntilItIsWoken()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        FluidTable fluids = builder.Build();
        Entity box = builder.Box(Vector3.Zero);
        builder.Lay(box, 2, Vector3.Zero);
        builder.Run(10, 1f / 60);
        builder.Physics.IsAwake(box).Should().BeFalse();

        fluids.Set(box, new Vector3(0, 1, 0), Vector3.UnitY, Vector3.Zero, 2, 0.5f, 0.05f);
        builder.Run(1, 1f / 60);
        float asleep = builder.World.Transforms.GetWorldPosition(box).Y;
        builder.Physics.Wake(box);
        builder.Run(10, 1f / 60);

        asleep.Should().BeApproximately(0, 0.02f);
        builder.World.Transforms.GetWorldPosition(box).Y.Should().BeApproximately(1, 0.02f);
    }

    [Fact]
    public void ABodyTakenAwayLeavesItsFluid()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        FluidTable fluids = builder.Build();
        Entity first = builder.Box(Vector3.Zero);
        Entity second = builder.Box(new Vector3(3, 0, 0));
        builder.Lay(first, 2, Vector3.Zero);
        builder.Lay(second, 2, Vector3.Zero);

        builder.Physics.RemoveBody(first);
        builder.Run(5, 1f / 60);

        fluids.Count.Should().Be(1);
        fluids.Has(second).Should().BeTrue();
        builder.World.Transforms.GetWorldPosition(second).Y.Should().BeApproximately(0, 0.02f);
    }

    [Fact]
    public void OnlyADynamicBodyFloatsAndNumbersThatAreNoneChangeNothing()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        FluidTable fluids = builder.Build();
        Entity floor = builder.World.Floor();
        Entity box = builder.Box(new Vector3(0, 5, 0));

        Action still = () => builder.Lay(floor, 2, Vector3.Zero);
        fluids.Set(box, new Vector3(float.NaN, 0, 0), Vector3.UnitY, Vector3.Zero, 2, 0.5f, 0.05f);

        still.Should().Throw<ArgumentException>();
        fluids.Has(box).Should().BeFalse();
    }

    [Fact]
    public void AStepWithBodiesInAFluidAllocatesNothing()
    {
        using FluidTableTestsBuilder builder = new FluidTableTestsBuilder();
        builder.Build();
        for (int i = 0; i < 16; i++)
        {
            Entity box = builder.Box(new Vector3(i * 3, 0.3f, 0));
            builder.Lay(box, 2, new Vector3(1, 0, 0));
        }

        builder.Run(2, 1f / 60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        builder.Physics.Step(1f / 60);
        long after = GC.GetAllocatedBytesForCurrentThread();

        (after - before).Should().Be(0);
    }
}

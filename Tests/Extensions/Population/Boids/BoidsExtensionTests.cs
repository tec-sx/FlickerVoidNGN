using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Boids.Tests;

public sealed class BoidsExtensionTests : IDisposable
{
    private readonly BoidsExtensionTestsBuilder _builder = new BoidsExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AFlockFliesTheCopiesOfItsEntitysBatch()
    {
        Game game = _builder.Build();
        _builder.AddBatch();

        _builder.Run(1);
        Instance[] first = _builder.Copies;
        _builder.Run(50);

        first.Should().HaveCount(12);
        _builder.Copies.Should().NotContain(first);
        game.Graphics!.GetScene(RenderLayers.World).InstanceBatches.CopyCount[0].Should().Be(12);
    }

    [Fact]
    public void AFlockFliesAboutItsEntity()
    {
        Game game = _builder.Build();
        _builder.AddBatch();

        _builder.Run(500);

        InstanceBatches drawn = game.Graphics!.GetScene(RenderLayers.World).InstanceBatches;
        Vector3 middle = Vector3.Zero;
        for (int i = 0; i < 12; i++)
        {
            middle += drawn.Copies[0][i].Position / 12;
        }

        Vector3.Distance(middle, new Vector3(3, 10, 0)).Should().BeLessThan(9);
    }

    [Fact]
    public void AFlockHoldsStillWhilePaused()
    {
        Game game = _builder.Build();
        _builder.AddBatch();
        _builder.Run(5);
        Instance[] before = _builder.Copies;

        game.Pauses.Set(game.Tags.Declare("Pause.Test"), true);
        _builder.Run(20);

        _builder.Copies.Should().Equal(before);
    }

    [Fact]
    public void AFlockIsSeenAtItsStartWhileEditing()
    {
        _builder.Editing().Build();
        _builder.AddBatch();

        _builder.Run(1);
        Instance[] before = _builder.Copies;
        _builder.Run(20);

        before.Should().HaveCount(12);
        _builder.Copies.Should().Equal(before);
    }

    [Fact]
    public void AFlockWithoutABatchWaitsForOne()
    {
        _builder.Build();
        _builder.Run(5);

        _builder.AddBatch();
        _builder.Run(1);

        _builder.Copies.Should().HaveCount(12);
    }

    [Fact]
    public void AFlockOnAnInactiveEntityWaits()
    {
        Game game = _builder.Build();
        _builder.AddBatch();
        _builder.Run(2);
        Instance[] before = _builder.Copies;

        game.Entities.SetActive(_builder.Birds, false);
        _builder.Run(10);

        _builder.Copies.Should().Equal(before);
    }

    [Fact]
    public void AFlockGoesWithItsEntity()
    {
        Game game = _builder.Build();
        _builder.AddBatch();
        _builder.Run(2);

        game.Entities.Destroy(_builder.Birds);
        _builder.Run(2);

        _builder.Extension.Flocks!.Count.Should().Be(0);
    }

    [Fact]
    public void AGameThatDrawsNothingReadsTheSameScene()
    {
        _builder.WithoutGraphics().Build();

        _builder.Run(5);

        _builder.Extension.Flocks!.Get(_builder.Birds).Count.Should().Be(12);
    }
}

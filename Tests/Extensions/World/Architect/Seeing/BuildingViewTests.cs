using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Architect.Seeing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Xunit;

namespace Straylight.Extensions.Architect.Tests.Seeing;

public sealed class BuildingViewTests : IDisposable
{
    private const string Roof = "\"roofs\": [ { \"id\": 60, \"storey\": 1, \"kind\": \"hip\", \"pitch\": 35, \"overhang\": 0.3 } ]";

    private readonly ArchitectExtensionTestsBuilder _builder = new ArchitectExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheHouseStaysClosedWhileTheViewerIsOutside()
    {
        Game game = Build();
        PutViewer(game, new Vector3(-3, 0, 3));

        _builder.Run(1);

        game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeFalse();
        _builder.Extension.View.Building.Should().Be(Entity.None);
        _builder.Extension.View.Storey.Should().Be(-1);
    }

    [Fact]
    public void GoingInOpensRoofAndUpperStoreyDownToTheCeilingWithoutAJump()
    {
        Game game = Build();
        Entity viewer = PutViewer(game, new Vector3(-3, 0, 3));
        _builder.Run(0.1f);
        game.Transforms.SetWorld(viewer, new Vector3(2, 0, 3), Quaternion.Identity);
        float last = float.MaxValue;
        float largest = 0;
        float smallest = float.MaxValue;

        for (int i = 0; i < 150; i++)
        {
            _builder.Run();
            Cutaway cut = game.Lighting.Indoors.Cutaway;
            cut.OpensHouse.Should().BeTrue();
            if (last < float.MaxValue)
            {
                largest = MathF.Max(largest, last - cut.Top);
            }

            last = cut.Top;
            smallest = MathF.Min(smallest, cut.Top);
        }

        largest.Should().BeLessThanOrEqualTo(6.01f * ArchitectExtensionTestsBuilder.FrameSeconds);
        smallest.Should().BeApproximately(2.99f, 0.001f, "the ground floor is three metres high");
        Cutaway rest = game.Lighting.Indoors.Cutaway;
        rest.Top.Should().Be(smallest);
        rest.Soft.Should().Be(0, "a house at rest is cut clean");
        _builder.Extension.View.Storey.Should().Be(0);
        _builder.Extension.View.IsUnseen(new Vector3(2, 4, 3)).Should().BeTrue();
        _builder.Extension.View.IsUnseen(new Vector3(2, 1, 3)).Should().BeFalse();
        _builder.Extension.View.IsUnseen(new Vector3(20, 4, 3)).Should().BeFalse("another house keeps its roof");
    }

    [Fact]
    public void GoingUpTakesTheCutUpToTheNextCeiling()
    {
        Game game = Build();
        Entity viewer = PutViewer(game, new Vector3(2, 0, 3));
        _builder.Run(3);

        float floor = _builder.Buildings.GetPlan(_builder.Building).Storeys[1].Level;
        game.Transforms.SetWorld(viewer, new Vector3(2, floor, 3), Quaternion.Identity);
        _builder.Run(3);

        _builder.Extension.View.Storey.Should().Be(1);
        game.Lighting.Indoors.Cutaway.Top.Should().BeGreaterThan(floor + 2);
        game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeTrue("the roof is still open");
    }

    [Fact]
    public void AStairsFirstStepsDownAreStillTheUpperStorey()
    {
        Game game = Build();
        float floor = _builder.Buildings.GetPlan(_builder.Building).Storeys[1].Level;
        Entity viewer = PutViewer(game, new Vector3(2, floor, 3));
        _builder.Run(0.1f);

        game.Transforms.SetWorld(viewer, new Vector3(2, floor - 0.5f, 3), Quaternion.Identity);
        _builder.Run();
        _builder.Extension.View.Storey.Should().Be(1);

        game.Transforms.SetWorld(viewer, new Vector3(2, floor - 0.7f, 3), Quaternion.Identity);
        _builder.Run();
        _builder.Extension.View.Storey.Should().Be(0);
    }

    [Fact]
    public void GoingOutClosesTheHouseUpToItsRidgeAndThenLetsItGo()
    {
        Game game = Build();
        Entity viewer = PutViewer(game, new Vector3(2, 0, 3));
        _builder.Run(3);
        game.Transforms.SetWorld(viewer, new Vector3(-3, 0, 3), Quaternion.Identity);
        _builder.Run();

        game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeTrue("it closes, it does not snap shut");
        _builder.Run(3);

        game.Lighting.Indoors.Cutaway.OpensHouse.Should().BeFalse();
        game.Lighting.Indoors.Cutaway.OpensRoom.Should().BeFalse();
        _builder.Extension.View.Building.Should().Be(Entity.None);
    }

    [Fact]
    public void AStillViewerCostsNoMemory()
    {
        Game game = Build();
        PutViewer(game, new Vector3(2, 0, 3));
        _builder.Run(3);
        BuildingView view = _builder.Extension.View;
        view.Update(0.02f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            view.Update(0.02f);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        allocated.Should().Be(0);
    }

    private Game Build()
    {
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 1, string.Empty) + ", " + ArchitectExtensionTestsBuilder.Storey(1, "3.2", "3", 21, string.Empty);
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.House(storeys, Roof), string.Empty);
        return _builder.Build();
    }

    private Entity PutViewer(Game game, Vector3 place)
    {
        Entity viewer = game.Entities.Create();
        Transform transform = Transform.Identity;
        transform.Position = place;
        game.Transforms.Add(viewer, in transform, Entity.None);
        _builder.Extension.View.Viewer = viewer;
        return viewer;
    }
}

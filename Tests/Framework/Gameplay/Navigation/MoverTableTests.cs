using System.Numerics;
using AwesomeAssertions;
using Straylight.Framework.Entities;
using Xunit;

namespace Straylight.Framework.Gameplay.Navigation.Tests;

/// <summary>Movers told where to go, walking their ways, steered, turning, and blocked.</summary>
public sealed class MoverTableTests
{
    [Fact]
    public void AMoverWalksRoundABoxAtItsSpeedAndArrivesOnce()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        builder.Box(new Vector3(0, 1, 0), new Vector3(1, 1, 1));
        Entity walker = builder.Walker(new Vector3(-5, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(5, 0, 0), false);
        List<Vector3> places = builder.Track(walker, 10);
        int arrivals = movers.Arrived.Length;
        builder.Frame();

        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        arrivals.Should().Be(1);
        movers.Arrived.Length.Should().Be(0);
        places[^1].X.Should().BeApproximately(5, 0.01f);
        places[^1].Z.Should().BeApproximately(0, 0.01f);
        float seconds = places.Count * builder.FrameSeconds;
        seconds.Should().BeInRange(10.2f / 2 - 0.1f, 11.5f / 2 + 0.1f);
        Vector3[] walked = places.ToArray();
        PathFinderTestsBuilder.KeepsOutOf(walked, new Vector2(-1, -1), new Vector2(1, 1), 0.1f).Should().BeTrue();
    }

    [Fact]
    public void AMoverRunsAtItsRunSpeedAndTellsItsVelocity()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(new Vector3(-5, 0, 0), 1.5f);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(5, 0, 0), true);
        builder.Run(1);

        movers.GetSpeed(walker).Should().BeApproximately(3, 0.01f);
        movers.GetVelocity(walker).X.Should().BeApproximately(3, 0.01f);
        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(-2, 0.06f);
    }

    [Fact]
    public void AMoverTurnsToWhereItWalksAtItsTurnSpeed()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Place(new Vector3(0, 0, 0));
        MoverDescription description = MoverDescription.Of(1);
        description.TurnSpeed = MathF.PI;
        movers.Add(walker, description);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(5, 0, 0), false);
        builder.Run(0.25f);
        Vector3 halfway = NavigationManagerTestsBuilder.Forward(builder.Transforms.GetWorldRotation(walker));
        builder.Run(0.5f);
        Vector3 turned = NavigationManagerTestsBuilder.Forward(builder.Transforms.GetWorldRotation(walker));

        MathF.Atan2(halfway.X, halfway.Z).Should().BeApproximately(MathF.PI / 4, 0.06f);
        turned.X.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void FacingTurnsInPlaceAndTellsWhenItIsDone()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(new Vector3(1, 0, 1), 1);
        builder.Frame();

        movers.Face(walker, new Vector3(1, 0, -5));
        int faced = 0;
        float seconds = 0;
        while (faced == 0 && seconds < 2)
        {
            builder.Frame();
            seconds += builder.FrameSeconds;
            faced = movers.Faced.Length;
        }

        Vector3 forward = NavigationManagerTestsBuilder.Forward(builder.Transforms.GetWorldRotation(walker));
        faced.Should().Be(1);
        seconds.Should().BeApproximately(0.5f, 0.05f);
        forward.Z.Should().BeApproximately(-1, 0.001f);
        builder.Transforms.GetWorldPosition(walker).Should().Be(new Vector3(1, 0, 1));
        movers.GetState(walker).Should().Be(MoverStateType.Idle);
    }

    [Fact]
    public void AMoverWithABodyIsMovedThroughThePhysicsWithItsPlaceOverItsFeet()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.BodyWalker(new Vector3(-3, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(3, 0, 0), false);
        float seconds = builder.RunUntilArrived(walker, 6);
        builder.Run(0.05f);

        seconds.Should().BeApproximately(3, 0.05f);
        Vector3 place = builder.Transforms.GetWorldPosition(walker);
        place.X.Should().BeApproximately(3, 0.01f);
        place.Y.Should().BeApproximately(0.9f, 0.15f);
        builder.Physics.GetVelocity(walker).Length().Should().BeLessThan(0.01f);
    }

    [Fact]
    public void AMoverOnAFastFrameRateWalksAtItsSpeedThoughThePhysicsStepsLessOften()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        builder.FrameSeconds = 1f / 144;
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.BodyWalker(new Vector3(-3, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(3, 0, 0), false);
        float seconds = builder.RunUntilArrived(walker, 6);

        seconds.Should().BeApproximately(3, 0.05f);
    }

    [Fact]
    public void APointThatCannotBeReachedIsWalkedToTheNearestPointThatCan()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        builder.Box(new Vector3(4, 1, 0), new Vector3(0.5f, 1, 10));
        Entity walker = builder.Walker(new Vector3(-3, 0, 0), 3);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(5.5f, 0, 0), false);
        builder.RunUntilArrived(walker, 6).Should().BeGreaterThan(0);

        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        builder.Transforms.GetWorldPosition(walker).X.Should().BeInRange(3, 3.5f - builder.Options.WalkerRadius + 0.05f);
    }

    [Fact]
    public void NoGroundWhereItGoesBlocksIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(5, 5);
        Entity walker = builder.Walker(new Vector3(0, 0, 0), 1);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(40, 0, 0), false);
        builder.Frame();

        movers.Blocked.Length.Should().Be(1);
        movers.Blocked[0].Point.Should().Be(new Vector3(40, 0, 0));
        movers.GetState(walker).Should().Be(MoverStateType.Blocked);
        builder.Frame();
        movers.Blocked.Length.Should().Be(0);
    }

    [Fact]
    public void ASteeredMoverSlidesAlongAWallAndStopsWhenTold()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        builder.Box(new Vector3(3, 1, 0), new Vector3(1, 1, 3));
        Entity walker = builder.Walker(new Vector3(0, 0, 0), 2);
        builder.Frame();

        movers.Steer(walker, Vector2.Normalize(new Vector2(1, 1)), false);
        builder.Run(2);
        Vector3 place = builder.Transforms.GetWorldPosition(walker);
        movers.Stop(walker);
        builder.Frame();

        place.X.Should().BeLessThan(2 - builder.Options.WalkerRadius + builder.Options.CellSize);
        place.Z.Should().BeGreaterThan(1.5f);
        builder.Navigation.Paths.IsWalkable(place).Should().BeTrue();
        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        movers.GetSpeed(walker).Should().Be(0);
    }

    [Fact]
    public void AnObstacleDroppedInTheWayIsWalkedRoundOnceTheGroundSettles()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(new Vector3(-6, 0, 0), 1);
        builder.Frame();
        movers.MoveTo(walker, new Vector3(6, 0, 0), false);
        builder.Frame();

        builder.Box(new Vector3(0, 1, 0), new Vector3(0.5f, 1, 3));
        List<Vector3> places = builder.Track(walker, 20);

        places[^1].X.Should().BeApproximately(6, 0.01f);
        PathFinderTestsBuilder.KeepsOutOf(places.ToArray(), new Vector2(-0.5f, -3), new Vector2(0.5f, 3), 0.1f).Should().BeTrue();
    }

    [Fact]
    public void APlaceSetFromOutsideIsFollowed()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(new Vector3(-6, 0, 0), 2);
        builder.Frame();
        movers.MoveTo(walker, new Vector3(6, 0, 3), false);
        builder.Run(0.5f);

        Transform place = builder.Transforms.GetLocal(walker);
        place.Position = new Vector3(4, 0, -4);
        builder.Transforms.SetLocal(walker, place);
        float seconds = builder.RunUntilArrived(walker, 10);

        seconds.Should().BeApproximately(Vector2.Distance(new Vector2(4, -4), new Vector2(6, 3)) / 2, 0.1f);
        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(6, 0.01f);
    }

    [Fact]
    public void AMoverItsClipsDriveGoesOnlyAsFarAsTheyMoveIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Place(new Vector3(0, 0, 0));
        MoverDescription description = MoverDescription.Of(5);
        description.UsesRootMotion = true;
        movers.Add(walker, description);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(5, 0, 0), false);
        builder.Run(0.5f);
        float still = builder.Transforms.GetWorldPosition(walker).X;
        for (int i = 0; i < 10; i++)
        {
            movers.ApplyRootMotion(walker, new Vector3(0, 0, 0.1f), 0);
            builder.Frame();
        }

        still.Should().Be(0);
        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void MoveToNearArrivesOnceTheWayLeftIsShortEnough()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity walker = builder.Walker(new Vector3(-4, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(4, 0, 0), false, 1.5f);
        builder.RunUntilArrived(walker, 10);

        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(2.5f, 0.04f);
    }

    [Fact]
    public void ADestroyedMoverIsForgotten()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationManager navigation = builder.Build();
        builder.Floor(10, 10);
        Entity first = builder.Walker(new Vector3(-4, 0, 0), 2);
        Entity second = builder.Walker(new Vector3(-4, 0, 2), 2);
        builder.Frame();
        navigation.Movers.MoveTo(second, new Vector3(4, 0, 2), false);

        Entity[] destroyed = { first };
        navigation.RemoveDestroyed(destroyed);
        float seconds = builder.RunUntilArrived(second, 10);

        navigation.Movers.Has(first).Should().BeFalse();
        navigation.Movers.Count.Should().Be(1);
        seconds.Should().BeApproximately(4, 0.05f);
    }
}

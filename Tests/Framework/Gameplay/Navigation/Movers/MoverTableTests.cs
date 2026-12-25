using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Navigation.Tests.Ground;
using Straylight.Framework.Physics;

namespace Straylight.Framework.Navigation.Tests.Movers;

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
    public void MoversToldToGoBeforeTheirGroundIsBuiltStandUntilItIs()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        NavigationManager navigation = builder.WithWorkers(3).Build();
        MoverTable movers = navigation.Movers;
        builder.Floor(40, 40);
        Entity walker = builder.Walker(new Vector3(-1, 0, 0), 2);
        Entity steered = builder.Walker(new Vector3(0, 0, 5), 2);

        movers.MoveTo(walker, new Vector3(1, 0, 0), false);
        movers.Steer(steered, new Vector2(1, 0), false);
        builder.Frame();
        bool ready = navigation.Paths.IsReady;
        Vector3 stood = builder.Transforms.GetWorldPosition(walker);
        int frames = 0;
        while (!navigation.Paths.IsReady && frames < 5000)
        {
            Thread.Sleep(1);
            builder.Frame();
            movers.Blocked.Length.Should().Be(0);
            frames++;
        }

        builder.Run(1.2f);

        ready.Should().BeFalse();
        stood.X.Should().Be(-1);
        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(1, 0.01f);
        builder.Transforms.GetWorldPosition(steered).X.Should().BeGreaterThan(2);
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
        place.Y.Should().BeApproximately(0.9f, 0.01f);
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

    [Theory]
    [InlineData(30f, 0.8f)]
    [InlineData(60f, 1.6f)]
    [InlineData(144f, 1.6f)]
    [InlineData(144f, 2.8f)]
    [InlineData(165f, 2.8f)]
    [InlineData(240f, 0.8f)]
    [InlineData(240f, 1.4f)]
    [InlineData(240f, 5f)]
    [InlineData(1000f, 2f)]
    public void AWalkerKeepsItsSpeedAtAnyFrameRateWithABodyAndWithout(float rate, float speed)
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(15, 5);
        builder.FrameSeconds = 1 / rate;
        Entity body = builder.BodyWalker(new Vector3(-12, 0, 1), speed);
        Entity bare = builder.Walker(new Vector3(-12, 0, -1), speed);
        builder.Frame();

        movers.MoveTo(body, new Vector3(14, 0, 1), false);
        movers.MoveTo(bare, new Vector3(14, 0, -1), false);
        builder.Run(3);

        float walked = builder.Transforms.GetWorldPosition(body).X + 12;
        float walkedBare = builder.Transforms.GetWorldPosition(bare).X + 12;
        float step = speed * PhysicsManager.StepSeconds * 2;
        walked.Should().BeInRange(speed * 3 * 0.99f - step, speed * 3 * 1.01f);
        walkedBare.Should().BeInRange(speed * 3 * 0.99f, speed * 3 * 1.01f);
    }

    [Fact]
    public void ABodyPutElsewhereBetweenStepsIsFollowed()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(15, 5);
        builder.FrameSeconds = 1f / 240;
        Entity walker = builder.BodyWalker(new Vector3(-12, 0, 0), 1);
        builder.Frame();
        movers.MoveTo(walker, new Vector3(14, 0, 0), false);
        builder.Run(0.5f);

        builder.Physics.SetPlace(walker, new Vector3(5, 0.9f, 0), Quaternion.Identity);
        builder.Run(1);

        builder.Transforms.GetWorldPosition(walker).X.Should().BeInRange(5.9f, 6.05f);
    }

    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(-1f, 1f, 1f)]
    [InlineData(1f, 0f, 1f)]
    [InlineData(1f, 1f, -1f)]
    [InlineData(float.NaN, 1f, 1f)]
    [InlineData(1f, float.PositiveInfinity, 1f)]
    public void AMoverThatWouldNeverArriveIsRefused(float speed, float runSpeed, float turnSpeed)
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        Entity walker = builder.Place(Vector3.Zero);
        MoverDescription description = MoverDescription.Of(speed);
        description.RunSpeed = runSpeed;
        description.TurnSpeed = turnSpeed;

        Action add = () => movers.Add(walker, description);

        add.Should().Throw<ArgumentException>();
        movers.Has(walker).Should().BeFalse();
    }

    [Fact]
    public void AnAskThatIsNoPlaceEndsAtOnce()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        Entity far = builder.Walker(new Vector3(-2, 0, 0), 1);
        Entity nowhere = builder.Walker(new Vector3(0, 0, 0), 1);
        Entity facing = builder.Walker(new Vector3(2, 0, 0), 1);
        Entity steered = builder.Walker(new Vector3(4, 0, 0), 1);
        Entity turned = builder.Walker(new Vector3(6, 0, 0), 1);
        builder.Frame();

        movers.MoveTo(far, new Vector3(1e30f, 0, 0), false);
        movers.MoveTo(nowhere, new Vector3(float.NaN, 0, 0), false);
        movers.Face(facing, new Vector3(float.NaN, 0, 0));
        movers.Steer(steered, new Vector2(float.NaN, 1), false);
        movers.ApplyRootMotion(turned, Vector3.Zero, 1e30f);
        builder.Frame();
        MoverEvent[] blocked = movers.Blocked.ToArray();
        movers.ApplyRootMotion(turned, Vector3.Zero, float.NaN);
        builder.Frame();

        blocked.Select(item => item.Entity).Should().BeEquivalentTo(new[] { far, nowhere, facing });
        movers.GetState(steered).Should().Be(MoverStateType.Idle);
        Quaternion rotation = builder.Transforms.GetWorldRotation(turned);
        rotation.Length().Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void ACrowdToldToGoAtOnceFindsItsWaysOverAFewFramesInTurn()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        builder.Options.WaysPerFrame = 10;
        NavigationManager navigation = builder.Build();
        MoverTable movers = navigation.Movers;
        builder.Floor(20, 20);
        List<Entity> crowd = new List<Entity>();
        for (int i = 0; i < 35; i++)
        {
            crowd.Add(builder.Walker(new Vector3(-17 + i, 0, -10), 2));
        }

        builder.Frame();
        List<int> ways = new List<int>();
        for (int i = 0; i < 35; i++)
        {
            movers.MoveTo(crowd[i], new Vector3(-17 + i, 0, 10), false);
        }

        for (int frame = 0; frame < 5; frame++)
        {
            builder.Frame();
            ways.Add(navigation.Statistics.Paths);

            // The first ten ask again each frame, as a task that follows something does; the rest still get their turns.
            for (int i = 0; i < 10 && frame < 3; i++)
            {
                movers.MoveTo(crowd[i], new Vector3(-17 + i, 0, 9), false);
            }
        }

        ways.Should().OnlyContain(count => count <= 10);
        navigation.Statistics.PathsWaiting.Should().Be(0);
        crowd.Should().OnlyContain(walker => movers.GetSpeed(walker) > 1.9f);
        movers.Blocked.Length.Should().Be(0);
    }

    [Fact]
    public void FindingWaysAllocatesNothingOnceTheArraysHaveGrown()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(10, 10);
        builder.Box(new Vector3(0, 1, 0), new Vector3(1, 1, 1));
        Entity walker = builder.Walker(new Vector3(-5, 0, 0), 2);
        for (int i = 0; i < 40; i++)
        {
            movers.MoveTo(walker, new Vector3(5 - i % 2 * 10, 0, 0), false);
            builder.Frame();
        }

        long allocated = Allocations.Least(() =>
        {
            for (int i = 0; i < 40; i++)
            {
                movers.MoveTo(walker, new Vector3(5 - i % 2 * 10, 0, 0), false);
                builder.Frame();
            }
        });

        allocated.Should().Be(0);
    }

    [Fact]
    public void ABurdenSlowsAMoverInWhateverItMovesThrough()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(20, 20);
        Entity walker = builder.Walker(new Vector3(-10, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(10, 0, 0), false);
        movers.SetMedium(walker, 0.5f, 0);
        movers.SetBurden(walker, 0.5f);
        builder.Run(2);

        builder.Transforms.GetWorldPosition(walker).X.Should().BeApproximately(-9, 0.1f);
    }

    [Fact]
    public void AMediumSlowsAMoverAndLiftsItWithoutAJump()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(20, 20);
        Entity walker = builder.Walker(new Vector3(-10, 0, 0), 2);
        builder.Frame();

        movers.MoveTo(walker, new Vector3(10, 0, 0), false);
        movers.SetMedium(walker, 0.5f, 0.6f);
        builder.Frame();
        float first = builder.Transforms.GetWorldPosition(walker).Y;
        builder.Run(2);
        Vector3 place = builder.Transforms.GetWorldPosition(walker);
        movers.Stop(walker);
        movers.SetMedium(walker, 1, 0);
        builder.Run(1);

        first.Should().BeInRange(0.01f, 0.03f);
        place.Y.Should().BeApproximately(0.6f, 0.001f);
        place.X.Should().BeApproximately(-8, 0.1f);
        movers.GetLift(walker).Should().Be(0);
        builder.Transforms.GetWorldPosition(walker).Y.Should().BeApproximately(0, 0.001f);
    }

    [Fact]
    public void AMoverPutDownAfloatWalksTheGroundUnderIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        builder.Floor(20, 20);
        Entity swimmer = builder.Walker(new Vector3(0, 4, 0), 2);
        builder.Frame();

        movers.PutLifted(swimmer, 4);
        movers.MoveTo(swimmer, new Vector3(5, 0, 0), false);
        builder.Run(5);

        Vector3 place = builder.Transforms.GetWorldPosition(swimmer);
        place.X.Should().BeApproximately(5, 0.01f);
        place.Y.Should().BeApproximately(4, 0.01f);
    }

    [Fact]
    public void AMoverCarriesWhatHangsOnIt()
    {
        using NavigationManagerTestsBuilder builder = new NavigationManagerTestsBuilder();
        MoverTable movers = builder.Build().Movers;
        Entity walker = builder.Walker(Vector3.Zero, 2);
        Entity before = builder.Transforms.GetCarrier(walker);

        movers.Remove(walker);

        before.Should().Be(walker);
        builder.Transforms.GetCarrier(walker).Should().Be(Entity.None);
    }
}

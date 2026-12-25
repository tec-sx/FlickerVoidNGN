using System.Numerics;
using Straylight.Extensions.Architect.Elevators;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Navigation.Movers;
using Straylight.Tests;

namespace Straylight.Extensions.Architect.Tests.Elevators;

/// <summary>Lifts called, ridden, stopped at the door, switched off and saved, on <see cref="ArchitectExtensionTestsBuilder"/>.</summary>
public sealed class ElevatorTableTests
{
    private const string First = "00000000000000d1";
    private const string Crate = "00000000000000c1";
    private const string Lift = "\"id\": 50, \"x\": 6.6, \"z\": 4.6, \"heading\": 180, \"width\": 1.6, \"depth\": 1.6, \"from\": 0, \"to\": 2";
    private static readonly Vector3 Upstairs = new Vector3(2, 6.2f, 2);

    // Three storeys of a box with no stair: 0, 3.2 and 6.2 m.
    private static string Tower(string lift)
    {
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, string.Empty) + ", " + ArchitectExtensionTestsBuilder.Storey(1, "3.2", "2.8", 15, string.Empty) + ", " +
            ArchitectExtensionTestsBuilder.Storey(2, "6.2", "2.8", 25, string.Empty);
        return ArchitectExtensionTestsBuilder.House(storeys, "\"elevators\": [ { " + lift + " } ]");
    }

    private static string BodyWalker(int number, float x, float z)
    {
        string id = number.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        string place = string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0}, 0.9, {1}]", x, z);
        return "{ \"id\": \"" + id + "\", \"name\": \"Walker\", \"transform\": { \"position\": " + place + " }, " +
            "\"rigidBody\": { \"kind\": \"kinematic\", \"shape\": { \"capsule\": [0.3, 1.8] }, \"layer\": \"character\" }, \"mover\": { \"speed\": 1.5, \"groundOffset\": 0.9 } }";
    }

    private static Elevator Start(ArchitectExtensionTestsBuilder builder, string entries)
    {
        builder.WithBuilding(Tower(Lift), entries).Build();
        builder.RunUntilWalkable();
        Elevator? elevator = builder.Buildings.Elevators.Find(builder.Building, 50);
        elevator.Should().NotBeNull(builder.LogText());
        return elevator!;
    }

    private static List<ElevatorEventType> RunAndListen(ArchitectExtensionTestsBuilder builder, float seconds)
    {
        List<ElevatorEventType> heard = new List<ElevatorEventType>();
        EventList<ElevatorEvent> events = builder.Game.Events.Get<ElevatorEvent>();
        for (float t = 0; t < seconds; t += ArchitectExtensionTestsBuilder.FrameSeconds)
        {
            builder.Run();
            foreach (ElevatorEvent told in events.AsSpan())
            {
                heard.Add(told.Type);
            }
        }

        return heard;
    }

    [Fact]
    public void AShaftGoesThroughEveryFloorAboveItsLowestStopAndNobodyWalksIntoIt()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Start(builder, string.Empty);

        builder.CastDown(6.6f, 8.5f, 4.6f, 20).Should().BeApproximately(8.5f - 2.29f, 0.02f, "one falls through two floors onto the cab's roof");
        builder.CastAlongZ(6.4f, 4.5f, 1, 20).Should().BeLessThan(2.8f, "the door is shut");
        builder.Game.Navigation.Paths.IsWalkable(new Vector3(6.6f, 0, 4.6f)).Should().BeFalse("the pit is no ground");
        builder.Game.Navigation.Paths.IsWalkable(new Vector3(6.6f, 0, 3f)).Should().BeTrue();
        builder.FindPart("shaft.1.50").IsNone.Should().BeFalse();
        builder.FindPart("liftDoor.2.50.1").IsNone.Should().BeFalse();
        builder.FindPart("cab.50").IsNone.Should().BeFalse();
        Entity cab = builder.FindPart("cab.50");
        Entity leaf = builder.FindPart("liftDoor.50.3");
        builder.Game.Transforms.GetCarrier(cab).Should().Be(cab);
        builder.Game.Transforms.GetCarrier(builder.FindPart("cabRail.50")).Should().Be(cab);
        builder.Game.Transforms.GetCarrier(leaf).Should().Be(leaf, "it slides on the cab");
        builder.CountWarnings().Should().Be(0, builder.LogText());
    }

    [Fact]
    public void ACallBringsTheCabWhichStopsWithinAMillimetreAndOpensBothDoorsThere()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, string.Empty);
        ElevatorTable elevators = builder.Buildings.Elevators;
        EventList<ElevatorEvent> events = builder.Game.Events.Get<ElevatorEvent>();
        List<ElevatorEventType> heard = new List<ElevatorEventType>();
        elevators.Call(elevator, 2);
        float fastest = 0;
        float jerk = 0;
        float before = 0;
        for (int i = 0; i < 900 && elevator.Phase != ElevatorPhaseType.Open; i++)
        {
            builder.Run();
            fastest = MathF.Max(fastest, elevator.Velocity);
            jerk = MathF.Max(jerk, MathF.Abs(elevator.Velocity - before));
            before = elevator.Velocity;
            if (elevator.Phase == ElevatorPhaseType.Moving)
            {
                elevator.Door.Should().Be(0);
            }

            foreach (ElevatorEvent told in events.AsSpan())
            {
                heard.Add(told.Type);
            }
        }

        builder.Run(0.1f);
        elevator.Stop.Should().Be(2);
        elevator.Height.Should().Be(6.2f);
        builder.Game.Transforms.GetWorldPosition(elevator.Cab).Y.Should().BeApproximately(6.2f, 0.001f);
        fastest.Should().BeApproximately(1.5f, 0.0001f);
        jerk.Should().BeLessThan(ElevatorTable.Acceleration * ArchitectExtensionTestsBuilder.FrameSeconds * 2, "it is never thrown to a halt");
        heard.Should().Equal(ElevatorEventType.Left, ElevatorEventType.Arrived, ElevatorEventType.Opened);
        Vector3 leaf = builder.Game.Transforms.GetWorldPosition(elevator.GetStop(2).LeafA);
        MathF.Abs(leaf.X - 6.6f).Should().BeGreaterThan(0.35f, "the leaf has slid aside");
        builder.CastAlongZ(6.6f, 7.2f, 1, 20).Should().BeGreaterThan(4, "one sees into the cab");

        List<ElevatorEventType> after = RunAndListen(builder, 7);
        after.Should().Contain(ElevatorEventType.Shut, "it is empty");
    }

    [Fact]
    public void APersonSentTwoStoreysUpTakesTheLiftByThemselves()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 1, 1));
        Entity walker = builder.Find(First);
        MoverTable movers = builder.Game.Navigation.Movers;
        movers.MoveTo(walker, Upstairs, false);
        float worst = 0;
        int rode = 0;
        for (int i = 0; i < 3000 && movers.GetState(walker) != MoverStateType.Idle; i++)
        {
            builder.Run();
            if (elevator.Phase == ElevatorPhaseType.Moving && elevator.IsRiding(walker) && movers.GetGround(walker).Y > 0.01f)
            {
                float feet = builder.Game.Transforms.GetWorldPosition(walker).Y - 0.9f;
                float floor = builder.Game.Transforms.GetWorldPosition(elevator.Cab).Y;
                worst = MathF.Max(worst, MathF.Abs(feet - floor));
                rode++;
            }
        }

        Vector3 stands = movers.GetGround(walker);
        Vector3.Distance(stands, Upstairs).Should().BeLessThan(0.3f, "they stand at " + stands + " " + movers.GetState(walker));
        rode.Should().BeGreaterThan(100);
        worst.Should().BeLessThan(0.01f);
        elevator.IsRiding(walker).Should().BeFalse();
        Vector3 down = builder.Walk(walker, new Vector3(1, 0, 1), 60);
        down.Y.Should().BeApproximately(0.9f, 0.1f, "and they come down again");
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    public void ARidersFeetStayOnTheCabsFloorAtAnyRateOfFrames(int rate)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 1, 1));
        Entity walker = builder.Find(First);
        builder.Game.Navigation.Movers.MoveTo(walker, Upstairs, false);
        float worst = 0;
        int rode = 0;
        for (int i = 0; i < 60 * rate && rode < rate * 2; i++)
        {
            builder.Game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / rate));
            builder.Game.RunFrame();
            if (elevator.Phase == ElevatorPhaseType.Moving && elevator.Height > 0.02f)
            {
                float feet = builder.Game.Transforms.GetWorldPosition(walker).Y - 0.9f;
                worst = MathF.Max(worst, MathF.Abs(feet - builder.Game.Transforms.GetWorldPosition(elevator.Cab).Y));
                rode++;
            }
        }

        rode.Should().BeGreaterThan(rate);
        worst.Should().BeLessThan(0.01f);
    }

    [Fact]
    public void EightRideApartAndTheRestWaitForTheNextRide()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        List<string> people = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            people.Add(BodyWalker(0xd1 + i, 0.6f + (i % 5), 1 + (i / 5)));
        }

        Elevator elevator = Start(builder, string.Join(", ", people));
        MoverTable movers = builder.Game.Navigation.Movers;
        List<Entity> all = new List<Entity>();
        for (int i = 0; i < 10; i++)
        {
            Entity walker = builder.Find((0xd1 + i).ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
            all.Add(walker);
            movers.MoveTo(walker, new Vector3(1 + (i % 5 * 0.7f), 6.2f, 1 + (i / 5)), false);
        }

        int most = 0;
        float closest = float.MaxValue;
        for (int i = 0; i < 8000; i++)
        {
            builder.Run();
            if (elevator.Phase != ElevatorPhaseType.Moving)
            {
                continue;
            }

            List<Vector3> aboard = all.Select(movers.GetGround).Where(place => MathF.Abs(place.X - 6.6f) < 0.8f && MathF.Abs(place.Z - 4.6f) < 0.8f).ToList();
            most = Math.Max(most, aboard.Count);
            for (int a = 0; a < aboard.Count; a++)
            {
                for (int b = a + 1; b < aboard.Count; b++)
                {
                    closest = MathF.Min(closest, Vector3.Distance(aboard[a], aboard[b]));
                }
            }
        }

        most.Should().BeInRange(2, 8);
        closest.Should().BeGreaterThan(0.45f);
        all.Should().OnlyContain(walker => movers.GetGround(walker).Y > 6.1f);
        elevator.Phase.Should().Be(ElevatorPhaseType.Resting);
    }

    [Fact]
    public void ALooseCrateInTheCabRidesWithIt()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string crate = "{ \"id\": \"" + Crate + "\", \"name\": \"Crate\", \"transform\": { \"position\": [6.6, 0.3, 4.7] }, " +
            "\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"box\": [0.2, 0.2, 0.2] } } }";
        Elevator elevator = Start(builder, crate);

        builder.Buildings.Elevators.Call(elevator, 2);
        builder.Run(12);

        Vector3 place = builder.Game.Transforms.GetWorldPosition(builder.Find(Crate));
        elevator.Stop.Should().Be(2);
        place.Y.Should().BeInRange(6.3f, 6.7f, "it stands on the cab's floor: " + place);
    }

    [Fact]
    public void WhatStandsInTheDoorwayKeepsTheDoorOpen()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        string crate = "{ \"id\": \"" + Crate + "\", \"name\": \"Crate\", \"transform\": { \"position\": [2, 0.3, 1] }, " +
            "\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"box\": [0.2, 0.2, 0.2] } } }";
        Elevator elevator = Start(builder, crate);
        ElevatorTable elevators = builder.Buildings.Elevators;
        elevators.Call(elevator, 0);
        builder.Run(2);
        builder.Game.Physics.SetPlace(builder.Find(Crate), new Vector3(6.6f, 0.25f, 3.75f), Quaternion.Identity);
        elevators.Call(elevator, 1);
        builder.Run(5);
        ElevatorPhaseType blocked = elevator.Phase;
        float door = elevator.Door;
        builder.Game.Physics.SetPlace(builder.Find(Crate), new Vector3(2, 0.25f, 1), Quaternion.Identity);
        builder.Run(0.5f);
        ElevatorPhaseType shutting = elevator.Phase;
        builder.Game.Physics.SetPlace(builder.Find(Crate), new Vector3(6.6f, 0.25f, 3.75f), Quaternion.Identity);
        List<ElevatorEventType> heard = RunAndListen(builder, 2);
        builder.Game.Physics.SetPlace(builder.Find(Crate), new Vector3(2, 0.25f, 1), Quaternion.Identity);
        builder.Run(12);

        blocked.Should().Be(ElevatorPhaseType.Open);
        door.Should().Be(1);
        shutting.Should().Be(ElevatorPhaseType.Closing);
        heard.Should().StartWith(new ElevatorEventType[] { ElevatorEventType.Blocked, ElevatorEventType.Opened });
        elevator.Stop.Should().Be(1);
    }

    [Fact]
    public void SomebodyMayThinkAgainWhileTheyWaitAndWhileTheyRide()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 5, 1));
        Entity walker = builder.Find(First);
        ElevatorTable elevators = builder.Buildings.Elevators;
        MoverTable movers = builder.Game.Navigation.Movers;
        elevators.Call(elevator, 2);
        builder.Run(10);
        elevators.Ride(elevator, walker, 0, 2).Should().BeTrue();
        builder.Run(3);
        bool waited = elevator.IsRiding(walker);
        movers.MoveTo(walker, new Vector3(1, 0, 1), false);
        builder.Run(5);
        Vector3 away = movers.GetGround(walker);
        bool waits = elevator.IsRiding(walker);

        elevators.Ride(elevator, walker, 0, 2);
        for (int i = 0; i < 2000 && elevator.Height < 1; i++)
        {
            builder.Run();
        }

        elevators.Ride(elevator, walker, 0, 1);
        builder.Run(15);

        waited.Should().BeTrue();
        waits.Should().BeFalse("they walked away");
        Vector3.Distance(away, new Vector3(1, 0, 1)).Should().BeLessThan(0.2f);
        movers.GetGround(walker).Y.Should().BeApproximately(3.2f, 0.05f, "they got out on the way");
        movers.GetState(walker).Should().Be(MoverStateType.Idle);
        elevators.Ride(elevator, walker, 1, 1).Should().BeFalse();
    }

    [Fact]
    public void ALiftSwitchedOffTakesNoCallAndPathsGoAnotherWay()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 1, 1));
        Entity walker = builder.Find(First);
        elevator.SetStopEnabled(2, false);
        builder.Buildings.Elevators.Call(elevator, 2);
        builder.Run(3);
        ElevatorPhaseType stopped = elevator.Phase;
        elevator.SetEnabled(false);
        builder.Buildings.Elevators.Call(elevator, 1);
        builder.Run();

        Vector3 end = builder.Walk(walker, Upstairs, 20);

        stopped.Should().Be(ElevatorPhaseType.Resting);
        elevator.IsCalled(1).Should().BeFalse();
        end.Y.Should().BeApproximately(0.9f, 0.05f, "there is no way up");
        elevator.SetEnabled(true);
        elevator.SetStopEnabled(2, true);
        builder.Run();
        builder.Walk(walker, Upstairs, 60).Y.Should().BeGreaterThan(6);
    }

    [Fact]
    public void ASaveMadeOnTheWayGoesOnFromThereWithWhoRides()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 5, 1));
        Entity walker = builder.Find(First);
        builder.Game.Navigation.Movers.MoveTo(walker, Upstairs, false);
        for (int i = 0; i < 2000 && elevator.Height < 2; i++)
        {
            builder.Run();
        }

        float height = elevator.Height;
        builder.SaveAndLoad();
        Elevator? found = builder.Buildings.Elevators.Find(builder.Building, 50);
        float after = found!.Height;
        Entity rider = builder.Find(First);
        bool rides = found.IsRiding(rider);
        float feet = builder.Game.Navigation.Movers.GetGround(rider).Y;
        builder.Run(25);

        height.Should().BeInRange(2, 2.1f);
        after.Should().BeApproximately(height, 0.1f);
        rides.Should().BeTrue();
        feet.Should().BeApproximately(after, 0.1f);
        Vector3.Distance(builder.Game.Navigation.Movers.GetGround(rider), Upstairs).Should().BeLessThan(0.3f);
    }

    [Fact]
    public void RulesCallItRideItSwitchItOffAndAskWhereItIs()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, BodyWalker(0xd1, 5, 1));
        Entity walker = builder.Find(First);
        string lift = "\"building\": \"" + ArchitectExtensionTestsBuilder.BuildingId + "\", \"elevator\": 50";
        bool atGround = builder.Ask("{ \"type\": \"elevatorAt\", " + lift + ", \"storey\": \"Ground\" }", walker, Entity.None);
        builder.Apply("{ \"type\": \"callElevator\" }", walker, elevator.GetStop(1).LeafA);
        builder.Run(9);
        bool atFirst = builder.Ask("{ \"type\": \"elevatorAt\" }", walker, elevator.GetStop(1).LeafB);
        builder.Apply("{ \"type\": \"rideElevator\", \"to\": \"top\", " + lift + " }", walker, Entity.None);
        builder.Run(35);
        float rode = builder.Game.Navigation.Movers.GetGround(walker).Y;
        builder.Apply("{ \"type\": \"enableElevator\", " + lift + ", \"on\": false }", walker, Entity.None);

        atGround.Should().BeTrue();
        atFirst.Should().BeTrue();
        rode.Should().BeApproximately(6.2f, 0.05f);
        elevator.IsEnabled.Should().BeFalse();
    }

    [Theory]
    [InlineData("\"to\": 2", "\"to\": 9", "its elevator 50 names a storey that is not in the building; it runs from Ground to Storey 2.")]
    [InlineData("\"to\": 2", "\"to\": 0", "its elevator 50 has one stop left: it is left out.")]
    [InlineData("\"x\": 6.6", "\"x\": 7.4", "its wall 6 on Ground runs through the shaft of elevator 50.")]
    [InlineData("\"heading\": 180", "\"heading\": 0", "its elevator 50's door on Ground opens onto no floor.")]
    public void WhatIsWrongWithALiftIsTold(string written, string instead, string told)
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(Tower(Lift.Replace(written, instead, StringComparison.Ordinal)), string.Empty).Build();

        builder.LogText().Should().Contain(told);
    }

    [Fact]
    public void AStoreyItSkipsHasNoDoor()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(Tower(Lift + ", \"skips\": [1]"), string.Empty).Build();

        builder.Buildings.Elevators.Find(builder.Building, 50)!.StopCount.Should().Be(2);
        builder.FindPart("shaft.1.50").IsNone.Should().BeFalse();
        builder.FindPart("liftDoor.1.50.1").IsNone.Should().BeTrue();
    }

    [Fact]
    public void APlatformHasNoShaftAndRailsRoundItsHoles()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        builder.WithBuilding(Tower(Lift + ", \"kind\": \"platform\""), BodyWalker(0xd1, 1, 1)).Build();
        builder.RunUntilWalkable();
        builder.FindPart("shaft.50").IsNone.Should().BeTrue();
        builder.FindPart("rail.1").IsNone.Should().BeFalse();

        Vector3 up = builder.Walk(builder.Find(First), Upstairs, 60);

        up.Y.Should().BeApproximately(7.1f, 0.1f);
    }

    [Fact]
    public void AFrameOfLiftsAllocatesNothing()
    {
        using ArchitectExtensionTestsBuilder builder = new ArchitectExtensionTestsBuilder();
        Elevator elevator = Start(builder, string.Empty);
        ElevatorTable elevators = builder.Buildings.Elevators;
        elevators.Call(elevator, 1);
        builder.Run(12);
        elevators.Call(elevator, 2);

        long made = Allocations.Least(Many);

        elevator.Phase.Should().Be(ElevatorPhaseType.Moving);
        made.Should().Be(0);

        void Many()
        {
            for (int i = 0; i < 20; i++)
            {
                elevators.Update(0.001f);
            }
        }
    }
}

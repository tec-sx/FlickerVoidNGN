using System.Numerics;
using Straylight.Extensions.Vehicles.Seats;
using Straylight.Extensions.Vehicles.Tests.Files;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Vehicles.Tests.Seats;

public class VehicleSeatsTests
{
    [Fact]
    public void SomeoneSeatedRidesAlongWithNoBodyAndIsAsTheyWereOnceTheyLeave()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleSeats seats = builder.Vehicles.Seats;
        Entity person = builder.AddPerson(new Vector3(3, 0, 0));
        builder.Game.Navigation.Movers.Steer(person, new Vector2(1, 0), false);
        builder.Run(0.2f);

        seats.Seat(builder.Vehicle, 0, person).Should().BeTrue();

        builder.Physics.HasBody(person).Should().BeFalse();
        builder.Game.Transforms.GetParent(person).Should().Be(builder.Vehicle);
        Vector3 middle = builder.Game.Transforms.GetLocal(person).Position;
        Vector3.Distance(middle, new Vector3(0.35f, 0.47f, -0.1f)).Should().BeLessThan(0.001f, "their hips are on the seat, their back at its rest");
        builder.Game.Animation.Animators.GetParameter(person, "Sitting").Should().Be(1);
        seats.GetOccupant(builder.Vehicle, 0).Should().Be(person);
        Entity vehicle;
        int seat;
        seats.TryFindSeatOf(person, out vehicle, out seat).Should().BeTrue();
        vehicle.Should().Be(builder.Vehicle);
        seat.Should().Be(0);
        builder.Drive(1);
        builder.Run(3);
        Vector3 off = builder.Game.Transforms.GetWorldPosition(person) - builder.Place;
        off.Length().Should().BeLessThan(1.4f);
        builder.Place.Z.Should().BeGreaterThan(5);

        seats.Unseat(person, new Vector3(4, 0, 0), Quaternion.Identity).Should().BeTrue();

        builder.Game.Transforms.GetParent(person).Should().Be(Entity.None);
        builder.Game.Transforms.GetWorldPosition(person).Should().Be(new Vector3(4, 0.9f, 0));
        builder.Physics.GetKind(person).Should().Be(BodyKindType.Kinematic);
        builder.Physics.GetLayer(person).Should().Be(PhysicsLayerType.Character);
        builder.Game.Animation.Animators.GetParameter(person, "Sitting").Should().Be(0);
        seats.TryFindSeatOf(person, out vehicle, out seat).Should().BeFalse();
        builder.Game.Navigation.Movers.MoveTo(person, new Vector3(4, 0, 6), false);
        builder.Run(2);
        builder.Game.Transforms.GetWorldPosition(person).Z.Should().BeGreaterThan(2, "they walk from where they stand");
    }

    [Fact]
    public void ASeatTakesOneAndALockedVehicleNone()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleSeats seats = builder.Vehicles.Seats;
        Entity first = builder.AddPerson(new Vector3(3, 0, 0));
        Entity second = builder.AddPerson(new Vector3(-3, 0, 0));

        seats.Seat(builder.Vehicle, 0, first).Should().BeTrue();
        seats.Seat(builder.Vehicle, 0, second).Should().BeFalse("it is taken");
        seats.Seat(builder.Vehicle, 1, first).Should().BeFalse("they sit already");
        builder.Vehicles.SetLocked(builder.Vehicle, true);
        seats.Seat(builder.Vehicle, 1, second).Should().BeFalse("it is locked");
        builder.Vehicles.SetLocked(builder.Vehicle, false);
        seats.Seat(builder.Vehicle, 1, second).Should().BeTrue();
        seats.Unseat(builder.Vehicle, Vector3.Zero, Quaternion.Identity).Should().BeFalse("it sits nowhere");
    }

    [Fact]
    public void TheNearestFreeSeatIsFound()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleSeats seats = builder.Vehicles.Seats;
        seats.GetSeatCount(builder.Vehicle).Should().Be(4);
        seats.FindDrivingSeat(builder.Vehicle).Should().Be(seats.FindSeat(builder.Vehicle, "Driver"));

        seats.FindFreeSeat(builder.Vehicle, new Vector3(3, 0, 0.5f)).Should().Be(0);
        seats.FindFreeSeat(builder.Vehicle, new Vector3(-3, 0, 0.5f)).Should().Be(1);
        builder.SitDown();
        seats.FindFreeSeat(builder.Vehicle, new Vector3(3, 0, 0.5f)).Should().Be(2);
        seats.FindSeat(builder.Vehicle, "Roof").Should().Be(-1);
    }

    [Fact]
    public void OneLeavesBesideTheirDoorFacingAwayFromIt()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity person = builder.SitDown();

        builder.Vehicles.Seats.Leave(person).Should().BeTrue();
        builder.Run();

        Vector3 place = builder.Game.Transforms.GetWorldPosition(person);
        place.X.Should().BeApproximately(1.45f, 0.01f);
        place.Y.Should().BeApproximately(0.9f, 0.01f);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(person));
        forward.X.Should().BeGreaterThan(0.99f);
        builder.Told.Should().Contain(e => e.Type == VehicleEventType.Entered && e.Who == person && e.Index == 0);
        builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.Left && e.Who == person);
    }

    [Theory]
    [InlineData(1.45f, 0.5f)]
    [InlineData(1.1f, 0.1f)]
    public void WithAWallAtTheirDoorTheyLeaveOnTheOtherSide(float x, float thick)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar").WithWall(new Vector3(x, 0, 0), new Vector3(thick, 2, 6), "00000000000000b1");
        builder.Build();
        Entity person = builder.SitDown();

        builder.Vehicles.Seats.Leave(person).Should().BeTrue();

        builder.Game.Transforms.GetWorldPosition(person).X.Should().BeApproximately(-1.45f, 0.01f);
    }

    [Fact]
    public void ShutInOnEverySideTheyStayAndItIsTold()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.WithWall(new Vector3(1.2f, 0, 0), new Vector3(0.4f, 2, 6), "00000000000000b1").WithWall(new Vector3(-1.2f, 0, 0), new Vector3(0.4f, 2, 6), "00000000000000b2");
        builder.WithWall(new Vector3(0, 0, 2.3f), new Vector3(2, 2, 0.4f), "00000000000000b3").WithWall(new Vector3(0, 0, -2.3f), new Vector3(2, 2, 0.4f), "00000000000000b4");
        using (builder)
        {
            builder.Build();
            Entity person = builder.SitDown();

            builder.Vehicles.Seats.Leave(person).Should().BeFalse();
            builder.Run();

            builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0).Should().Be(person);
            builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.Blocked && e.Who == person);
        }
    }

    [Fact]
    public void NobodyStepsOverADrop()
    {
        // A pier as wide as the car on its left, wide on its right.
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithPreset("SmallCar").WithWall(new Vector3(-4, -10, 0), new Vector3(10, 10, 12), "00000000000000b1");
        builder.Build();
        Entity person = builder.SitDown();

        builder.Vehicles.Seats.Leave(person).Should().BeTrue();

        builder.Game.Transforms.GetWorldPosition(person).X.Should().BeLessThan(-1);
    }

    [Fact]
    public void AVehicleThatGoesLeavesItsPeopleStandingWhereTheyCan()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity person = builder.SitDown();
        builder.Run();

        builder.Game.Entities.Destroy(builder.Vehicle);
        builder.Run(0.1f);

        builder.Game.Entities.IsAlive(person).Should().BeTrue();
        builder.Physics.HasBody(person).Should().BeTrue();
        builder.Game.Transforms.GetParent(person).Should().Be(Entity.None);
        builder.Game.Transforms.GetWorldPosition(person).Y.Should().BeGreaterThan(0.85f);
    }

    [Fact]
    public void OneWhoIsDestroyedLeavesTheirSeatFreeAndTheCarParked()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity person = builder.SitDown();
        int shapes = builder.Physics.Shapes.Count;

        builder.Game.Entities.Destroy(person);
        builder.Run();

        builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0).Should().Be(Entity.None);
        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeFalse();
        builder.Physics.Shapes.Count.Should().Be(shapes - 1, "nobody is made with their shape any more");
    }

    [Fact]
    public void AFileReadAgainKeepsThoseWhoseSeatIsStillThere()
    {
        string two = VehicleFileTestsBuilder.Box.Replace("\"seats\": [", "\"seats\": [ { \"id\": \"guest\", \"sit\": [-0.4, 0.5, 0], \"stand\": [-1.4, 0, 0] },");
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle(VehicleTableTestsBuilder.TestFile);
        builder.Files.Add(VehicleTableTestsBuilder.TestFile, two);
        builder.Build();
        VehicleSeats seats = builder.Vehicles.Seats;
        Entity guest = builder.AddPerson(new Vector3(-3, 0, 0));
        Entity driver = builder.AddPerson(new Vector3(3, 0, 0));
        seats.Seat(builder.Vehicle, 0, guest).Should().BeTrue();
        seats.Seat(builder.Vehicle, 1, driver).Should().BeTrue();
        builder.Drive(0.5f);

        builder.Files.Add(VehicleTableTestsBuilder.TestFile, VehicleFileTestsBuilder.Box);
        builder.Game.Engine.Resources.NotifyChanged(VehicleTableTestsBuilder.TestFile);
        builder.Run(1.5f);

        seats.GetSeatCount(builder.Vehicle).Should().Be(1);
        seats.GetOccupant(builder.Vehicle, 0).Should().Be(driver);
        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeTrue();
        builder.Speed.Should().BeGreaterThan(1, "it is driven on");
        builder.Physics.HasBody(guest).Should().BeTrue();
        builder.Game.Transforms.GetWorldPosition(guest).X.Should().BeApproximately(-1.4f, 0.05f);
    }

    [Fact]
    public void ItsPlacesAreReachedByNameAndNotWrittenWithItsScene()
    {
        using VehicleTableTestsBuilder builder = Car();
        Vector3 position;
        Quaternion rotation;

        builder.Game.Animation.Reaches.TryGetPlace(builder.Vehicle, "Driver.Stand", out position, out rotation).Should().BeTrue();
        position.X.Should().BeApproximately(1.45f, 0.01f);
        Vector3.Transform(Vector3.UnitZ, rotation).X.Should().BeLessThan(-0.99f, "one who gets in faces the car");
        builder.Game.Animation.Reaches.TryGetPlace(builder.Vehicle, "Driver.Handle", out position, out rotation).Should().BeTrue();
        position.X.Should().BeInRange(0.6f, 0.9f);
        position.Y.Should().BeInRange(0.6f, 1.1f);
        builder.Game.Animation.Reaches.TryGetPlace(builder.Vehicle, "Exhaust", out position, out rotation).Should().BeTrue();
        builder.Game.Animation.Reaches.TryGetPlace(builder.Vehicle, "Passenger.Hand.Left", out position, out rotation).Should().BeFalse();
        builder.Game.Components.Find("reach")!.Has(builder.Vehicle).Should().BeFalse();
        Vector3.Distance(builder.Game.Animation.Reaches.GetPoint(builder.Vehicle), new Vector3(0.8f, 0.8f, -0.3f)).Should().BeLessThan(0.6f, "it is reached at the driver's door");
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        return builder;
    }
}

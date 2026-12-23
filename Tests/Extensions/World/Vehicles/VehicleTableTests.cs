using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Tests.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;

namespace Straylight.Extensions.Vehicles.Tests;

public class VehicleTableTests
{
    [Fact]
    public void AVehicleInASceneIsABodyOnWheelsWithItsPartsUnderIt()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        Entity car = builder.Vehicle;

        builder.LogText().Should().BeEmpty();
        builder.Vehicles.Count.Should().Be(1);
        builder.Physics.GetKind(car).Should().Be(BodyKindType.Dynamic);
        builder.Physics.IsObstacle(car).Should().BeTrue("paths go round it");
        builder.Physics.Wheels.GetWheelCount(car).Should().Be(4);
        Entity door = builder.Vehicles.FindPart(car, "door.1L");
        builder.Game.Transforms.GetParent(door).Should().Be(car);
        builder.Game.Names.GetName(door).Should().Be("door.1L");
        builder.Vehicles.FindVehicle(door).Should().Be(car);
        builder.Vehicles.FindVehicle(car).Should().Be(car);
        builder.Vehicles.FindVehicle(builder.Find("0000000000000001")).Should().Be(Entity.None);
        Entity wheel = builder.Vehicles.FindPart(car, "wheel.2R");
        builder.Game.Transforms.GetLocal(wheel).Position.Should().Be(new Vector3(-0.7f, 0.3f, -1.2f));
        builder.Vehicles.FindPart(car, "wing").Should().Be(Entity.None);
    }

    [Fact]
    public void ItsPartsHaveTheSameIdsOnEveryRun()
    {
        EntityId[] first = IdsOfParts();
        EntityId[] second = IdsOfParts();

        first.Should().OnlyHaveUniqueItems();
        second.Should().Equal(first);
    }

    [Fact]
    public void AMotorcycleStandsOnTwoWheels()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("Motorcycle");
        builder.Build();

        builder.Physics.Wheels.GetWheelCount(builder.Vehicle).Should().Be(2);
        builder.Vehicles.FindPart(builder.Vehicle, "wheel.1").Should().NotBe(Entity.None);
        builder.Run(5);
        Vector3 up = Vector3.Transform(Vector3.UnitY, builder.Game.Transforms.GetWorldRotation(builder.Vehicle));
        up.Y.Should().BeGreaterThan(0.99f);
    }

    [Fact]
    public void AVehicleStandsParkedWhereItWasDrawn()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("Van");
        builder.Build();

        builder.Run(2);

        builder.Game.Transforms.GetWorldPosition(builder.Vehicle).Length().Should().BeLessThan(0.003f);
        builder.Physics.Wheels.IsResting(builder.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void ItIsWrittenAsItWasRead()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle("Test.slvehicle", more: ", \"locked\": true");
        builder.Build();

        builder.Write(builder.Vehicle).Should().Be("{\"file\":\"Test.slvehicle\",\"locked\":true}");
        builder.Vehicles.IsLocked(builder.Vehicle).Should().BeTrue();
    }

    [Theory]
    [InlineData("Nowhere.slvehicle", "")]
    [InlineData("Broken.slvehicle", "")]
    [InlineData("", "")]
    public void AFileThatCannotBeReadIsToldAndMakesNoVehicle(string file, string more)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle(file, more: more);
        builder.Files.Add("Broken.slvehicle", "{ \"mass\": ");
        builder.Build();

        builder.Vehicles.Count.Should().Be(0);
        builder.Physics.HasBody(builder.Vehicle).Should().BeFalse();
        builder.LogText().Should().Contain("vehicle");
    }

    [Fact]
    public void WhatGoesTakesItsPartsAndItsModelWithIt()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar").WithVehicle(VehiclesExtension.SmallCar, new Vector3(5, 0, 0), id: "00000000000000c2");
        builder.Build();
        Entity one = builder.Vehicle;
        Entity other = builder.Find("00000000000000c2");
        Entity door = builder.Vehicles.FindPart(one, "door.1L");
        Entity kept = builder.Vehicles.FindPart(other, "door.1L");
        int shapes = builder.Physics.Shapes.Count;

        builder.Game.Entities.Destroy(one);
        builder.Run();

        builder.Vehicles.Count.Should().Be(1);
        builder.Game.Entities.IsAlive(door).Should().BeFalse();
        builder.Game.Entities.IsAlive(kept).Should().BeTrue();
        builder.Vehicles.FindVehicle(door).Should().Be(Entity.None);
        builder.Physics.Shapes.Count.Should().Be(shapes, "the other still stands on it");
        builder.Vehicles.Remove(other);
        builder.Physics.Shapes.Count.Should().Be(shapes - 1);
        builder.Physics.HasBody(other).Should().BeFalse();
        builder.Run();
        builder.Game.Entities.IsAlive(other).Should().BeTrue("only the vehicle was taken off it");
    }

    [Fact]
    public void AChangedFileMakesItsVehiclesAgainWhereTheyStand()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle(VehicleTableTestsBuilder.TestFile);
        builder.Build();
        Entity car = builder.Vehicle;
        builder.Run(1);
        builder.Physics.SetVelocity(car, new Vector3(0, 0, 5));
        EntityId body = builder.Game.Names.GetId(builder.Vehicles.FindPart(car, "body"));

        builder.Files.Add(VehicleTableTestsBuilder.TestFile, VehicleFileTestsBuilder.Box.Replace("\"mass\": 1000", "\"mass\": 1400").Replace("\"parts\": [ ", "\"parts\": [ { \"id\": \"flag\", \"pieces\": [ { \"box\": [0.1, 1, 0.1], \"material\": \"paint\" } ] }, "));
        builder.Game.Engine.Resources.NotifyChanged(VehicleTableTestsBuilder.TestFile);
        builder.Run();

        builder.Vehicles.GetFile(car).Mass.Should().Be(1400);
        builder.Physics.GetDescription(car).Mass.Should().Be(1400);
        builder.Vehicles.FindPart(car, "flag").Should().NotBe(Entity.None);
        builder.Game.Names.GetId(builder.Vehicles.FindPart(car, "body")).Should().Be(body);
        builder.Physics.GetVelocity(car).Z.Should().BeGreaterThan(4, "it rolls on");
    }

    [Fact]
    public void ABrokenChangeKeepsTheVehicleAsItWas()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle(VehicleTableTestsBuilder.TestFile);
        builder.Build();
        VehicleFile before = builder.Vehicles.GetFile(builder.Vehicle);

        builder.Files.Add(VehicleTableTestsBuilder.TestFile, "{ \"mass\": ");
        builder.Game.Engine.Resources.NotifyChanged(VehicleTableTestsBuilder.TestFile);
        builder.Run();

        builder.Vehicles.GetFile(builder.Vehicle).Should().BeSameAs(before);
        builder.LogText().Should().Contain("can't be read");
    }

    [Theory]
    [InlineData("SmallCar")]
    [InlineData("Van")]
    [InlineData("Truck")]
    [InlineData("Motorcycle")]
    public void TheCheckHasNothingToSayOfThePresets(string name)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder();
        Straylight.Framework.Game game = builder.Build();

        bool read = builder.Extension.Check(game, VehiclesExtension.Folder + name + ".slvehicle");

        read.Should().BeTrue();
        builder.LogText().Should().BeEmpty();
        builder.Extension.Check(game, "Start.slscene").Should().BeFalse();
    }

    [Theory]
    [InlineData("\"centerOfMass\": [0, 0.5, 0]", "\"centerOfMass\": [0, 1.4, 0]", "roll over")]
    [InlineData("\"centerOfMass\": [0, 0.5, 0]", "\"centerOfMass\": [0, 0.5, 2]", "tips over")]
    [InlineData("\"torque\": 190", "\"torque\": 40", "climb")]
    [InlineData("\"torque\": 190", "\"torque\": 900", "spin")]
    [InlineData("\"driven\": true", "\"driven\": false", "only rolls")]
    [InlineData("\"position\": [0, 0.2, 0]", "\"position\": [0, 0, 0]", "scrapes")]
    [InlineData("\"sit\": [0.4, 0.5, 0]", "\"sit\": [0.4, 0.5, 0], \"stand\": [0.5, 0, 0]", "under its hull")]
    public void TheCheckTellsWhatWouldDriveBadly(string from, string to, string told)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder();
        builder.Files.Add(VehicleTableTestsBuilder.TestFile, VehicleFileTestsBuilder.Box.Replace(from, to));
        builder.Files.Add("Paint.slmat", "{ }");

        builder.Extension.Check(builder.Build(), VehicleTableTestsBuilder.TestFile);

        builder.LogText().Should().Contain(told);
        builder.LogText().Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle();
    }

    private static EntityId[] IdsOfParts()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        List<EntityId> ids = new List<EntityId>();
        Entity child = builder.Game.Transforms.GetFirstChild(builder.Vehicle);
        while (!child.IsNone)
        {
            ids.Add(builder.Game.Names.GetId(child));
            child = builder.Game.Transforms.GetNextSibling(child);
        }

        return ids.ToArray();
    }
}

using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Extensions.Vehicles.Tests.Files;
using Straylight.Extensions.Vehicles.Wear;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Vehicles.Tests.Wear;

public class VehicleWearTests
{
    [Fact]
    public void AKnockAtTheNoseHarmsOnlyTheFront()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleWear wear = builder.Vehicles.Wear;

        Entity block = builder.Throw(new Vector3(0, 0.6f, 3), new Vector3(0, 0, -9), 400);
        builder.Run(0.5f);

        wear.GetCondition(builder.Vehicle, VehicleSideType.Front).Should().BeInRange(0.35f, 0.65f);
        wear.GetCondition(builder.Vehicle, VehicleSideType.Rear).Should().Be(1);
        wear.GetCondition(builder.Vehicle, VehicleSideType.Left).Should().Be(1);
        wear.GetCondition(builder.Vehicle, VehicleSideType.Right).Should().Be(1);
        wear.GetCondition(builder.Vehicle, VehicleSideType.None).Should().Be(wear.GetCondition(builder.Vehicle, VehicleSideType.Front));
        VehicleEvent crash = builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.Crashed).Which;
        crash.Who.Should().Be(block);
        crash.Index.Should().Be((int)VehicleSideType.Front);
        crash.Speed.Should().BeApproximately(9, 1.5f);
        builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.Dented);
        builder.Told.Should().NotContain(e => e.Type == VehicleEventType.PartLost);
    }

    [Theory]
    [InlineData(20, 15)]
    [InlineData(400, 3)]
    public void WhatIsLightOrSlowDoesNothing(float mass, float speed)
    {
        using VehicleTableTestsBuilder builder = Car();

        builder.Throw(new Vector3(0, 0.6f, 3), new Vector3(0, 0, -speed), mass);
        builder.Run(0.5f);

        builder.Vehicles.Wear.GetCondition(builder.Vehicle, VehicleSideType.None).Should().Be(1);
        builder.Told.Should().BeEmpty();
    }

    [Fact]
    public void APersonRunOverHarmsNoCar()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.SitDown();
        builder.AddPerson(new Vector3(0, 0, 40));

        builder.Drive(1);
        builder.Run(7);

        builder.Vehicles.Wear.GetCondition(builder.Vehicle, VehicleSideType.None).Should().Be(1);
    }

    [Fact]
    public void AWreckedSideLosesItsPartsAndTheCarStillDrives()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleWear wear = builder.Vehicles.Wear;
        Entity bumper = builder.Vehicles.FindPart(builder.Vehicle, "bumper.front");
        bumper.Should().NotBe(Entity.None);

        wear.Damage(builder.Vehicle, new Vector3(0, 0.5f, 1.8f), 30);
        builder.Run(3);

        wear.GetCondition(builder.Vehicle, VehicleSideType.Front).Should().Be(0);
        builder.Vehicles.FindPart(builder.Vehicle, "bumper.front").Should().Be(Entity.None);
        builder.Vehicles.FindVehicle(bumper).Should().Be(Entity.None);
        builder.Physics.GetLayer(bumper).Should().Be(PhysicsLayerType.Debris);
        builder.Physics.GetKind(bumper).Should().Be(BodyKindType.Dynamic);
        builder.Game.Transforms.GetWorldPosition(bumper).Y.Should().BeLessThan(0.6f, "it lies on the ground");
        builder.Told.Should().Contain(e => e.Type == VehicleEventType.PartLost && e.Who == bumper);
        builder.Vehicles.FindPart(builder.Vehicle, "bumper.rear").Should().NotBe(Entity.None);
        builder.Vehicles.Wear.IsStalled(builder.Vehicle).Should().BeFalse();
        builder.SitDown();
        builder.Drive(1);
        builder.Run(2);
        builder.Speed.Should().BeGreaterThan(4);
    }

    [Fact]
    public void UnderAThirdEachKnockTakesTheNearestPartOff()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleWear wear = builder.Vehicles.Wear;
        wear.SetCondition(builder.Vehicle, VehicleSideType.Front, 0.4f);
        builder.Told.Clear();

        wear.Damage(builder.Vehicle, new Vector3(0, 0.4f, 1.8f), 5.5f);
        builder.Run();

        builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.PartLost);
    }

    [Fact]
    public void EveryPartThatComesOffFallsAndLies()
    {
        foreach (string name in new[] { "SmallCar", "Van", "Truck", "Motorcycle" })
        {
            using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset(name);
            builder.Build();
            List<Entity> parts = new List<Entity>();
            foreach (var part in builder.Vehicles.GetFile(builder.Vehicle).Parts)
            {
                Entity entity = builder.Vehicles.FindPart(builder.Vehicle, part.Id);
                builder.Vehicles.Wear.Detach(builder.Vehicle, part.Id).Should().Be(part.Detaches);
                if (part.Detaches)
                {
                    parts.Add(entity);
                }
            }

            parts.Should().NotBeEmpty();
            builder.Run(6);

            foreach (Entity part in parts)
            {
                builder.Game.Transforms.GetWorldPosition(part).Y.Should().BeInRange(-0.7f, 1.7f, name);
                builder.Physics.GetVelocity(part).Length().Should().BeLessThan(0.3f, name);
            }

            builder.Vehicles.Wear.Detach(builder.Vehicle, builder.Vehicles.GetFile(builder.Vehicle).Parts.First(p => p.Detaches).Id).Should().BeFalse("it is off already");
        }
    }

    [Fact]
    public void ARepairPutsEverythingBack()
    {
        using VehicleTableTestsBuilder builder = Car();
        VehicleWear wear = builder.Vehicles.Wear;
        EntityId id = builder.Game.Names.GetId(builder.Vehicles.FindPart(builder.Vehicle, "bumper.front"));
        wear.Damage(builder.Vehicle, new Vector3(0, 0.5f, 1.8f), 30);
        builder.Run(1);
        Entity lost = builder.Told.First(e => e.Type == VehicleEventType.PartLost).Who;

        wear.Repair(builder.Vehicle);
        builder.Run();

        wear.GetCondition(builder.Vehicle, VehicleSideType.None).Should().Be(1);
        builder.Game.Entities.IsAlive(lost).Should().BeFalse();
        Entity bumper = builder.Vehicles.FindPart(builder.Vehicle, "bumper.front");
        builder.Game.Names.GetId(bumper).Should().Be(id);
        builder.Game.Transforms.GetParent(bumper).Should().Be(builder.Vehicle);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWreckedFrontStallsOnlyWhatBreaksDownAndUntilRepaired(bool breaksDown)
    {
        string file = VehicleFileTestsBuilder.Box.Replace("\"seats\"", "\"damage\": { \"dentSpeed\": 4, \"wreckSpeed\": 14, \"breaksDown\": " + (breaksDown ? "true" : "false") + " }, \"seats\"");
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithVehicle(VehicleTableTestsBuilder.TestFile);
        builder.Files.Add(VehicleTableTestsBuilder.TestFile, file);
        builder.Build();
        builder.SitDown();
        builder.Vehicles.Wear.SetCondition(builder.Vehicle, VehicleSideType.Front, 0);

        builder.Drive(1);
        builder.Run(2);

        builder.Vehicles.Wear.IsStalled(builder.Vehicle).Should().Be(breaksDown);
        (builder.Speed > 1).Should().Be(!breaksDown);
        builder.Vehicles.Wear.Repair(builder.Vehicle);
        builder.Run(2);
        builder.Speed.Should().BeGreaterThan(1);
    }

    [Fact]
    public void ADentedSideIsDrawnDentedAndTheOthersAsBefore()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        Vehicle car = builder.Vehicles.Get(builder.Vehicle);
        int body = car.File.FindPart("body");
        Material?[] before = builder.Game.Graphics!.Meshes.GetMaterials(car.Parts[body]).ToArray();

        builder.Vehicles.Wear.SetCondition(builder.Vehicle, VehicleSideType.Front, 0.5f);
        builder.Run(0.1f);

        Material?[] after = builder.Game.Graphics.Meshes.GetMaterials(car.Parts[body]).ToArray();
        LookSlot[] slots = car.Model.Parts[body].Slots;
        int changed = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (after[i] != before[i])
            {
                changed++;
                slots[i].Side.Should().Be(VehicleSideType.Front);
            }
        }

        changed.Should().BeGreaterThan(0);
        builder.Vehicles.Wear.SetCondition(builder.Vehicle, VehicleSideType.Front, 1);
        builder.Game.Graphics.Meshes.GetMaterials(car.Parts[body]).ToArray().Should().Equal(before);
    }

    [Fact]
    public void AtMostTwentyFourPartsLieAboutAndTheOldestGoesFirst()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad();
        for (int i = 0; i < 25; i++)
        {
            builder.WithVehicle(VehiclesExtension.SmallCar, new Vector3((i - 12) * 4, 0, 0), id: (0x1000 + i).ToString("x16"));
        }

        using (builder)
        {
            builder.Build();
            List<Entity> bumpers = new List<Entity>();
            for (int i = 0; i < 25; i++)
            {
                Entity car = builder.Find((0x1000 + i).ToString("x16"));
                bumpers.Add(builder.Vehicles.FindPart(car, "bumper.front"));
                builder.Vehicles.Wear.Detach(car, "bumper.front").Should().BeTrue();
            }

            builder.Game.Entities.IsAlive(bumpers[0]).Should().BeFalse();
            builder.Game.Entities.IsAlive(bumpers[1]).Should().BeTrue();
            builder.Run();
            builder.Game.Entities.IsAlive(bumpers[24]).Should().BeTrue();
        }
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.Run();
        return builder;
    }
}

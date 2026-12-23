using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Lights;

namespace Straylight.Extensions.Vehicles.Tests.Lamps;

public class VehicleLampsTests
{
    [Fact]
    public void LampsThatAreOnLightTheRoadAheadAndTheRoadBehind()
    {
        using VehicleTableTestsBuilder builder = Car();
        LightTable lights = builder.Game.Graphics!.Lights;
        lights.Count.Should().Be(0);

        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Run();

        Lit(builder).Should().BeEquivalentTo(new VehicleLampType[] { VehicleLampType.Head, VehicleLampType.Head, VehicleLampType.Tail, VehicleLampType.Tail });
        Entity head = LightOf(builder, VehicleLampType.Head);
        Vector3 beam = Vector3.Transform(-Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(head));
        beam.Z.Should().BeGreaterThan(0.95f, "it shines the way the nose points");
        beam.Y.Should().BeInRange(-0.2f, -0.01f);
        builder.Game.Transforms.GetWorldPosition(head).Z.Should().BeGreaterThan(1.8f);

        builder.Vehicles.Lamps.SetOn(builder.Vehicle, false);
        builder.Run();
        lights.Count.Should().Be(0);
    }

    [Fact]
    public void BrakingBrightensTheTailLampsAndLettingGoDimsThem()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.SitDown();
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Drive(1);
        builder.Run(2);
        float dim = builder.Game.Graphics!.Lights.GetPoint(LightOf(builder, VehicleLampType.Tail)).Intensity;
        Material rolling = LensOf(builder, VehicleLampType.Tail);

        builder.Drive(0, 0, 1);
        builder.Run(0.1f);

        builder.Game.Graphics.Lights.GetPoint(LightOf(builder, VehicleLampType.Tail)).Intensity.Should().BeGreaterThan(2 * dim);
        LensOf(builder, VehicleLampType.Tail).Should().NotBeSameAs(rolling);
        builder.Drive(1);
        builder.Run(0.1f);
        LensOf(builder, VehicleLampType.Tail).Should().BeSameAs(rolling);
    }

    [Fact]
    public void OnlyADriversBeamsThrowShadows()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Run();
        builder.Game.Graphics!.Lights.GetSpot(LightOf(builder, VehicleLampType.Head)).CastsShadows.Should().BeFalse();

        builder.SitDown();

        builder.Game.Graphics.Lights.GetSpot(LightOf(builder, VehicleLampType.Head)).CastsShadows.Should().BeTrue();
    }

    [Fact]
    public void TheIndicatorsOfOneSideGoOnAndOff()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.Vehicles.Lamps.SetIndicators(builder.Vehicle, IndicatorType.Left);
        int on = 0;
        int changes = 0;
        bool was = false;
        for (int i = 0; i < 180; i++)
        {
            builder.Run();
            List<VehicleLampType> lit = Lit(builder);
            lit.Count.Should().BeOneOf(0, 2);
            bool now = lit.Count == 2;
            if (now)
            {
                on++;
                Entity light = LightOf(builder, VehicleLampType.Indicator);
                builder.Game.Transforms.GetWorldPosition(light).X.Should().BeGreaterThan(0.4f);
            }

            if (now != was)
            {
                changes++;
            }

            was = now;
        }

        on.Should().BeInRange(60, 120);
        changes.Should().BeInRange(6, 10);
    }

    [Fact]
    public void ADentedSideBreaksItsLampsUntilItIsRepaired()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Run();

        builder.Vehicles.Wear.SetCondition(builder.Vehicle, VehicleSideType.Front, 0.4f);
        Lit(builder).Should().BeEquivalentTo(new VehicleLampType[] { VehicleLampType.Tail, VehicleLampType.Tail });

        builder.Vehicles.Wear.Repair(builder.Vehicle);
        Lit(builder).Should().HaveCount(4);
    }

    [Fact]
    public void OfManyLitVehiclesTheNearestToTheMiddleOfThePictureLightTheWorld()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad();
        for (int i = 0; i < 12; i++)
        {
            builder.WithVehicle(VehiclesExtension.SmallCar, new Vector3(i * 4, 0, 0), id: "00000000000000d" + i.ToString("x"), more: ", \"lamps\": true");
        }

        builder.Build();
        builder.Run(0.1f);

        int lighting = 0;
        foreach (Entity entity in builder.Vehicles.Entities)
        {
            if (builder.Vehicles.Get(entity).LightsWorld)
            {
                lighting++;
            }
        }

        lighting.Should().Be(VehicleLamps.MostLit);
        builder.Game.Graphics!.Lights.Count.Should().Be(4 * VehicleLamps.MostLit);
    }

    [Fact]
    public void AVehicleTakenAwayTakesItsLightsAlong()
    {
        using VehicleTableTestsBuilder builder = Car();
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Run();

        builder.Vehicles.Remove(builder.Vehicle);
        builder.Run();

        builder.Game.Graphics!.Lights.Count.Should().Be(0);
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.Run();
        return builder;
    }

    private static List<VehicleLampType> Lit(VehicleTableTestsBuilder builder)
    {
        Vehicle car = builder.Vehicles.Get(builder.Vehicle);
        List<VehicleLampType> lit = new List<VehicleLampType>();
        for (int i = 0; i < car.Lights.Length; i++)
        {
            if (!car.Lights[i].IsNone)
            {
                lit.Add(car.Model.Lamps[i].Type);
            }
        }

        return lit;
    }

    private static Entity LightOf(VehicleTableTestsBuilder builder, VehicleLampType type)
    {
        Vehicle car = builder.Vehicles.Get(builder.Vehicle);
        for (int i = 0; i < car.Lights.Length; i++)
        {
            if (!car.Lights[i].IsNone && car.Model.Lamps[i].Type == type)
            {
                return car.Lights[i];
            }
        }

        Assert.Fail("No lamp of type " + type + " is lit.");
        return Entity.None;
    }

    private static Material LensOf(VehicleTableTestsBuilder builder, VehicleLampType type)
    {
        Vehicle car = builder.Vehicles.Get(builder.Vehicle);
        for (int part = 0; part < car.Parts.Length; part++)
        {
            LookSlot[] slots = car.Model.Parts[part].Slots;
            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (slots[slot].Lamp == type)
                {
                    return builder.Game.Graphics!.Meshes.GetMaterial(car.Parts[part], slot)!;
                }
            }
        }

        throw new InvalidOperationException("No lens of type " + type);
    }
}

using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Tests.Rules;

public class VehicleRulesTests
{
    [Fact]
    public void ARuleAsksWhatStateAVehicleIsIn()
    {
        using VehicleTableTestsBuilder builder = Car();

        Holds(builder, "vehicleState", "\"is\": \"parked\"").Should().BeTrue();
        Holds(builder, "vehicleState", "\"is\": \"driven\"").Should().BeFalse();
        Holds(builder, "vehicleState", "\"is\": \"locked\"").Should().BeFalse();
        builder.SitDown();
        builder.Drive(1);
        builder.Run(1);
        Holds(builder, "vehicleState", "\"is\": \"parked\"").Should().BeFalse();
        Holds(builder, "vehicleState", "\"is\": \"driven\"").Should().BeTrue();
        Holds(builder, "vehicleState", "\"is\": \"moving\"").Should().BeTrue();
        Holds(builder, "vehicleState", "\"is\": \"overturned\"").Should().BeFalse();
        Holds(builder, "vehicleState", "\"is\": \"stalled\"").Should().BeFalse();
    }

    [Fact]
    public void ARuleAsksForAFreeSeatAndForWear()
    {
        using VehicleTableTestsBuilder builder = Car();
        Holds(builder, "vehicleSeatFree", "\"seat\": \"Driver\"").Should().BeTrue();
        Holds(builder, "vehicleSeatFree", "").Should().BeTrue();
        Holds(builder, "vehicleSeatFree", "\"seat\": \"Roof\"").Should().BeFalse();
        Holds(builder, "vehicleCondition", "\"side\": \"front\"").Should().BeFalse();
        builder.SitDown();

        Apply(builder, "damageVehicle", "\"side\": \"front\", \"to\": 0.5");

        Holds(builder, "vehicleSeatFree", "\"seat\": \"Driver\"").Should().BeFalse();
        Holds(builder, "vehicleCondition", "\"side\": \"front\", \"below\": 0.66").Should().BeTrue();
        Holds(builder, "vehicleCondition", "\"side\": \"rear\"").Should().BeFalse();
        Holds(builder, "vehicleCondition", "\"below\": 0.66").Should().BeTrue("one of its sides is");
        Apply(builder, "damageVehicle", "\"speed\": 9, \"at\": [0, 0.5, -1.8]");
        Holds(builder, "vehicleCondition", "\"side\": \"rear\"").Should().BeTrue();
        Apply(builder, "repairVehicle", "");
        Holds(builder, "vehicleCondition", "").Should().BeFalse();
    }

    [Fact]
    public void ARuleLocksOpensAndTakesApart()
    {
        using VehicleTableTestsBuilder builder = Car();

        Apply(builder, "setVehicle", "\"locked\": true");
        Apply(builder, "openVehicleDoor", "\"door\": \"door.1L\"");

        builder.Vehicles.IsLocked(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.IsDoorOpen(builder.Vehicle, "door.1L").Should().BeTrue();
        Apply(builder, "openVehicleDoor", "\"door\": \"door.1L\", \"open\": false");
        builder.Vehicles.IsDoorOpen(builder.Vehicle, "door.1L").Should().BeFalse();
        Apply(builder, "setVehicle", "\"locked\": false");
        builder.Vehicles.IsLocked(builder.Vehicle).Should().BeFalse();
        Apply(builder, "detachVehiclePart", "\"part\": \"door.1L\"");
        builder.Vehicles.FindPart(builder.Vehicle, "door.1L").Should().Be(Entity.None);
    }

    [Fact]
    public void ARuleParksAVehicleWhereAnotherThingStandsOrWhereItWas()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar")
            .WithEntity("{ \"id\": \"00000000000000e1\", \"name\": \"Yard\", \"transform\": { \"position\": [20, 0, 8] } }");
        builder.Build();
        builder.Run(1);

        Apply(builder, "parkVehicle", "\"at\": \"00000000000000e1\"");
        builder.Run(1);

        Vector3.Distance(builder.Place, new Vector3(20, 0, 8)).Should().BeLessThan(0.01f);
        Entity driver = builder.SitDown();
        builder.Drive(1);
        builder.Run(3);
        builder.Place.Z.Should().BeGreaterThan(12);
        Apply(builder, "parkVehicle", "");
        builder.Run(1);
        Vector3.Distance(builder.Place, new Vector3(20, 0, 8)).Should().BeLessThan(3, "the driver is still in it and presses on");
        builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0).Should().Be(driver);
    }

    [Fact]
    public void ARuleNamesItsVehicleOrOneOfItsParts()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity door = builder.Vehicles.FindPart(builder.Vehicle, "door.1L");
        string id = builder.Game.Names.GetId(door).ToString();
        RuleContext nobody = Context(builder, Entity.None);

        Read(builder, "vehicleState", "\"is\": \"parked\", \"entity\": \"" + id + "\"").Evaluate(in nobody).Should().BeTrue();
        Read(builder, "vehicleState", "\"is\": \"parked\"").Evaluate(in nobody).Should().BeFalse("nothing is no vehicle");
    }

    private static Condition Read(VehicleTableTestsBuilder builder, string type, string fields)
    {
        return builder.Game.Rules.ReadCondition(Fields(type, fields));
    }

    private static bool Holds(VehicleTableTestsBuilder builder, string type, string fields)
    {
        RuleContext context = Context(builder, builder.Vehicle);
        return Read(builder, type, fields).Evaluate(in context);
    }

    private static void Apply(VehicleTableTestsBuilder builder, string type, string fields)
    {
        RuleContext context = Context(builder, builder.Vehicle);
        builder.Game.Rules.ReadEffect(Fields(type, fields)).Apply(in context);
    }

    private static JsonElement Fields(string type, string fields)
    {
        string json = "{ \"type\": \"" + type + "\"" + (fields.Length > 0 ? ", " + fields : "") + " }";
        return JsonDocument.Parse(json).RootElement;
    }

    private static RuleContext Context(VehicleTableTestsBuilder builder, Entity target)
    {
        return new RuleContext(Entity.None, target, builder.Game.Facts, builder.Game.EntityTags, builder.Game.Entities);
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.Run(1);
        return builder;
    }
}

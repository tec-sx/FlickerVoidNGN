using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>
/// Reads the conditions and effects of vehicles: <c>vehicleState</c>, <c>vehicleCondition</c> and <c>vehicleSeatFree</c>;
/// <c>setVehicle</c>, <c>openVehicleDoor</c>, <c>damageVehicle</c>, <c>detachVehiclePart</c>, <c>repairVehicle</c>,
/// <c>rightVehicle</c>, <c>parkVehicle</c>, <c>driveVehicle</c> and <c>hitchTrailer</c>.
/// </summary>
internal sealed class VehicleRules
{
    private static readonly string[] StateNames = new string[] { "driven", "parked", "moving", "stalled", "overturned", "locked", "lit", "towing", "flooded" };
    private static readonly string[] SideNames = new string[] { "", "front", "rear", "left", "right" };

    private static readonly string[] IndicatorNames = new string[] { "", "none", "left", "right", "both" };

    private readonly VehicleTable _vehicles;
    private readonly EntityNames _names;

    public VehicleRules(VehicleTable vehicles, EntityNames names)
    {
        _vehicles = vehicles;
        _names = names;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition(VehicleStateCondition.Name, ReadState);
        rules.RegisterCondition(VehicleWearCondition.Name, ReadWear);
        rules.RegisterCondition(VehicleSeatCondition.Name, ReadSeat);
        rules.RegisterEffect("setVehicle", ReadSet);
        rules.RegisterEffect("openVehicleDoor", ReadOpenDoor);
        rules.RegisterEffect("damageVehicle", ReadDamage);
        rules.RegisterEffect("detachVehiclePart", ReadDetach);
        rules.RegisterEffect("repairVehicle", ReadRepair);
        rules.RegisterEffect("rightVehicle", ReadRight);
        rules.RegisterEffect("parkVehicle", ReadPark);
        rules.RegisterEffect("driveVehicle", ReadDrive);
        rules.RegisterEffect("hitchTrailer", ReadHitch);
    }

    private Condition ReadState(FieldReader fields)
    {
        VehicleSubject subject = new VehicleSubject(_vehicles, _names, fields);
        int state = fields.Word("is"u8, StateNames, (int)VehicleStateType.Driven);
        VehicleStateCondition condition = new VehicleStateCondition(_vehicles, subject, (VehicleStateType)state);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadWear(FieldReader fields)
    {
        VehicleSubject subject = new VehicleSubject(_vehicles, _names, fields);
        VehicleSideType side = ReadSide(fields);
        float below = fields.Number("below"u8, 1, 0, 1);
        VehicleWearCondition condition = new VehicleWearCondition(_vehicles, subject, side, below);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadSeat(FieldReader fields)
    {
        VehicleSubject subject = new VehicleSubject(_vehicles, _names, fields);
        string seat = fields.Text("seat"u8, string.Empty);
        VehicleSeatCondition condition = new VehicleSeatCondition(_vehicles, subject, seat);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    // Only what it names is set; the rest stays as it is.
    private Effect ReadSet(FieldReader fields)
    {
        VehicleEffect effect = Make(fields, VehicleEffectType.Set);
        effect.Locked = ReadChoice(fields, "locked"u8);
        effect.Lamps = ReadChoice(fields, "lamps"u8);
        effect.Indicators = fields.Word("indicators"u8, IndicatorNames, 0) - 1;
        effect.Honks = fields.Switch("horn"u8, false);
        return effect;
    }

    private static bool? ReadChoice(FieldReader fields, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (!fields.TryGet(name, out value))
        {
            return null;
        }

        return fields.Switch(name, false);
    }

    private Effect ReadOpenDoor(FieldReader fields)
    {
        VehicleEffectType type = VehicleEffectType.ShutDoor;
        if (fields.Switch("open"u8, true))
        {
            type = VehicleEffectType.OpenDoor;
        }

        VehicleEffect effect = Make(fields, type);
        effect.Part = ReadPart(fields, "door"u8);
        return effect;
    }

    // A side left so sound, or a knock of a speed somewhere on it.
    private Effect ReadDamage(FieldReader fields)
    {
        float speed = fields.Number("speed"u8, 0, 0, 100);
        if (speed > 0)
        {
            VehicleEffect knock = Make(fields, VehicleEffectType.Knock);
            knock.Speed = speed;
            knock.Point = fields.Vector("at"u8, Vector3.UnitZ);
            return knock;
        }

        VehicleEffect effect = Make(fields, VehicleEffectType.SetCondition);
        effect.Side = ReadSide(fields);
        effect.Condition = fields.Number("to"u8, 0, 0, 1);
        return effect;
    }

    private Effect ReadDetach(FieldReader fields)
    {
        VehicleEffect effect = Make(fields, VehicleEffectType.Detach);
        effect.Part = ReadPart(fields, "part"u8);
        return effect;
    }

    private Effect ReadRepair(FieldReader fields)
    {
        return Make(fields, VehicleEffectType.Repair);
    }

    private Effect ReadRight(FieldReader fields)
    {
        return Make(fields, VehicleEffectType.Right);
    }

    private Effect ReadPark(FieldReader fields)
    {
        VehicleEffect effect = Make(fields, VehicleEffectType.Park);
        effect.At = fields.Id("at"u8);
        return effect;
    }

    // Along the rail named, or no further when none is.
    private Effect ReadDrive(FieldReader fields)
    {
        VehicleEffect effect = Make(fields, VehicleEffectType.Drive);
        effect.At = fields.Id("route"u8);
        effect.Speed = fields.Number("speed"u8, 6, 0.5f, 60);
        return effect;
    }

    // The trailer named, or the nearest behind when none is.
    private Effect ReadHitch(FieldReader fields)
    {
        VehicleEffectType type = VehicleEffectType.Unhitch;
        if (fields.Switch("hitched"u8, true))
        {
            type = VehicleEffectType.Hitch;
        }

        VehicleEffect effect = Make(fields, type);
        effect.At = fields.Id("trailer"u8);
        return effect;
    }

    private VehicleEffect Make(FieldReader fields, VehicleEffectType type)
    {
        VehicleSubject subject = new VehicleSubject(_vehicles, _names, fields);
        return new VehicleEffect(_vehicles, _names, subject, type);
    }

    private static string ReadPart(FieldReader fields, ReadOnlySpan<byte> name)
    {
        string part = fields.Text(name, string.Empty);
        if (part.Length == 0)
        {
            fields.Tell(name, "is left out.");
        }

        return part;
    }

    private static VehicleSideType ReadSide(FieldReader fields)
    {
        return (VehicleSideType)fields.Word("side"u8, SideNames, 0);
    }
}

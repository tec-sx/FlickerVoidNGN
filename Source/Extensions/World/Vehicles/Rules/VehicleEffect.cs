using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>An effect on the vehicle that is the target or the entity named; one that is no vehicle is left alone.</summary>
public sealed class VehicleEffect : Effect
{
    private readonly VehicleTable _vehicles;
    private readonly EntityNames _names;
    private readonly VehicleSubject _subject;

    public readonly VehicleEffectType Type;

    /// <summary>The door it opens or shuts, or the part it takes off.</summary>
    public string Part = string.Empty;

    /// <summary>The side it harms and how sound that is left.</summary>
    public VehicleSideType Side;
    public float Condition;

    /// <summary>How fast a knock is, and where on the vehicle, in its own space.</summary>
    public float Speed;
    public Vector3 Point;

    /// <summary>Where it is parked; none for where it was parked last.</summary>
    public EntityId At;

    internal VehicleEffect(VehicleTable vehicles, EntityNames names, VehicleSubject subject, VehicleEffectType type)
    {
        _vehicles = vehicles;
        _names = names;
        _subject = subject;
        Type = type;
    }

    public override void Apply(in RuleContext context)
    {
        Entity vehicle = _subject.Find(in context);
        if (vehicle.IsNone)
        {
            return;
        }

        switch (Type)
        {
            case VehicleEffectType.Lock:
                _vehicles.SetLocked(vehicle, true);
                break;
            case VehicleEffectType.Unlock:
                _vehicles.SetLocked(vehicle, false);
                break;
            case VehicleEffectType.OpenDoor:
                _vehicles.OpenDoor(vehicle, Part, true);
                break;
            case VehicleEffectType.ShutDoor:
                _vehicles.OpenDoor(vehicle, Part, false);
                break;
            case VehicleEffectType.SetCondition:
                _vehicles.Wear.SetCondition(vehicle, Side, Condition);
                break;
            case VehicleEffectType.Knock:
                Vector3 point = _vehicles.ToWorld(vehicle, Point);
                _vehicles.Wear.Damage(vehicle, point, Speed);
                break;
            case VehicleEffectType.Detach:
                _vehicles.Wear.Detach(vehicle, Part);
                break;
            case VehicleEffectType.Repair:
                _vehicles.Wear.Repair(vehicle);
                break;
            case VehicleEffectType.Right:
                _vehicles.Right(vehicle);
                break;
            default:
                Park(vehicle);
                break;
        }
    }

    private void Park(Entity vehicle)
    {
        Entity place = _names.Find(At);
        if (place.IsNone)
        {
            _vehicles.ParkAgain(vehicle);
            return;
        }

        _vehicles.ParkAt(vehicle, place);
    }
}

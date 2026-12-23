using System.Numerics;
using Straylight.Extensions.Vehicles.Lamps;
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

    /// <summary>Whether it is locked and its lamps are on, and which indicators blink (an <see cref="IndicatorType"/>); null and -1 leave them as they are.</summary>
    public bool? Locked;
    public bool? Lamps;
    public int Indicators = -1;
    public bool Honks;

    /// <summary>The door it opens or shuts, or the part it takes off.</summary>
    public string Part = string.Empty;

    /// <summary>The side it harms and how sound that is left.</summary>
    public VehicleSideType Side;
    public float Condition;

    /// <summary>How fast a knock is, and where on the vehicle, in its own space.</summary>
    public float Speed;
    public Vector3 Point;

    /// <summary>
    /// Where it is parked, none for where it was parked last; the rail it drives along at <see cref="Speed"/>,
    /// none to end that; or the trailer it takes, none for the nearest.
    /// </summary>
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
            case VehicleEffectType.Set:
                Set(vehicle);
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
            case VehicleEffectType.Drive:
                Drive(vehicle);
                break;
            case VehicleEffectType.Hitch:
                Hitch(vehicle);
                break;
            case VehicleEffectType.Unhitch:
                _vehicles.Towing.Unhitch(vehicle);
                break;
            default:
                Park(vehicle);
                break;
        }
    }

    private void Set(Entity vehicle)
    {
        if (Locked.HasValue)
        {
            _vehicles.SetLocked(vehicle, Locked.Value);
        }

        if (Lamps.HasValue)
        {
            _vehicles.Lamps.SetOn(vehicle, Lamps.Value);
        }

        if (Indicators >= 0)
        {
            _vehicles.Lamps.SetIndicators(vehicle, (IndicatorType)Indicators);
        }

        if (Honks)
        {
            _vehicles.Honk(vehicle);
        }
    }

    private void Drive(Entity vehicle)
    {
        Entity rail = _names.Find(At);
        if (_vehicles.HasRail(rail))
        {
            _vehicles.SetRoute(vehicle, rail, Speed);
        }
        else
        {
            _vehicles.SetRoute(vehicle, Entity.None, 0);
        }
    }

    private void Hitch(Entity vehicle)
    {
        Entity trailer = _names.Find(At);
        if (At == EntityId.None)
        {
            trailer = _vehicles.Towing.FindTrailer(vehicle);
        }

        if (!trailer.IsNone && _vehicles.Has(trailer))
        {
            _vehicles.Towing.Hitch(trailer, vehicle);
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

using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>
/// The condition "vehicleState": <c>{ "type": "vehicleState", "is": "driven" }</c>, or parked, moving, stalled, overturned,
/// locked, lit, towing or flooded, of the target or the entity named.
/// </summary>
public sealed class VehicleStateCondition : Condition
{
    public const string Name = "vehicleState";

    // In metres a second.
    private const float Moves = 0.5f;

    private readonly VehicleTable _vehicles;
    private readonly VehicleSubject _subject;
    private readonly VehicleStateType _state;

    internal VehicleStateCondition(VehicleTable vehicles, VehicleSubject subject, VehicleStateType state)
    {
        _vehicles = vehicles;
        _subject = subject;
        _state = state;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity vehicle = _subject.Find(in context);
        if (vehicle.IsNone)
        {
            return false;
        }

        switch (_state)
        {
            case VehicleStateType.Driven:
                return _vehicles.IsDriven(vehicle);
            case VehicleStateType.Parked:
                return _vehicles.IsParked(vehicle);
            case VehicleStateType.Moving:
                return MathF.Abs(_vehicles.GetSpeed(vehicle)) > Moves;
            case VehicleStateType.Stalled:
                return _vehicles.Wear.IsStalled(vehicle);
            case VehicleStateType.Overturned:
                return _vehicles.IsOverturned(vehicle);
            case VehicleStateType.Lit:
                return _vehicles.Lamps.IsOn(vehicle);
            case VehicleStateType.Towing:
                return !_vehicles.Towing.GetTrailer(vehicle).IsNone;
            case VehicleStateType.Flooded:
                return _vehicles.IsFlooded(vehicle);
            default:
                return _vehicles.IsLocked(vehicle);
        }
    }
}

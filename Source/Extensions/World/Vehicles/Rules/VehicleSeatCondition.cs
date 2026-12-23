using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>The condition "vehicleSeatFree": <c>{ "type": "vehicleSeatFree", "seat": "Passenger" }</c>, or any seat when none is named.</summary>
public sealed class VehicleSeatCondition : Condition
{
    public const string Name = "vehicleSeatFree";

    private readonly VehicleTable _vehicles;
    private readonly VehicleSubject _subject;
    private readonly string _seat;

    internal VehicleSeatCondition(VehicleTable vehicles, VehicleSubject subject, string seat)
    {
        _vehicles = vehicles;
        _subject = subject;
        _seat = seat;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity vehicle = _subject.Find(in context);
        if (vehicle.IsNone)
        {
            return false;
        }

        if (_seat.Length == 0)
        {
            return _vehicles.Seats.FindFreeSeat(vehicle, Vector3.Zero) >= 0;
        }

        int seat = _vehicles.Seats.FindSeat(vehicle, _seat);
        return seat >= 0 && _vehicles.Seats.GetOccupant(vehicle, seat).IsNone;
    }
}

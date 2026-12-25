using Straylight.Extensions.Vehicles.Seats;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Driving;

/// <summary>The condition "inVehicle": the instigator sits in a vehicle, or with <c>"driving": true</c> drives one.</summary>
internal sealed class InVehicleCondition : Condition
{
    public const string Name = "inVehicle";

    private readonly VehicleSeats _seats;
    private readonly RuleSubjectType _on;
    private readonly bool _driving;

    public InVehicleCondition(VehicleSeats seats, RuleSubjectType on, bool driving)
    {
        _seats = seats;
        _on = on;
        _driving = driving;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity who = context.Get(_on);
        Entity vehicle;
        int seat;
        if (!_seats.TryFindSeatOf(who, out vehicle, out seat))
        {
            return false;
        }

        return !_driving || _seats.FindDrivingSeat(vehicle) == seat;
    }
}

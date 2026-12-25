using Straylight.Extensions.Vehicles;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Driving;

/// <summary>
/// The effects "enterVehicle" and "leaveVehicle": <c>{ "type": "enterVehicle", "seat": "Driver", "run": false }</c> sends the instigator
/// into the target, or the vehicle of the <c>entity</c> named; with no seat, to drive when that is free.
/// </summary>
internal sealed class BoardEffect : Effect
{
    public const string EnterName = "enterVehicle";
    public const string LeaveName = "leaveVehicle";

    private readonly VehicleTable _vehicles;
    private readonly BoardingTable _boardings;
    private readonly EntityNames _names;

    public EntityId Vehicle;
    public string Seat = string.Empty;
    public bool Runs;
    public bool Leaves;

    public BoardEffect(VehicleTable vehicles, BoardingTable boardings, EntityNames names)
    {
        _vehicles = vehicles;
        _boardings = boardings;
        _names = names;
    }

    public override void Apply(in RuleContext context)
    {
        Entity who = context.Get(RuleSubjectType.Instigator);
        if (who.IsNone)
        {
            return;
        }

        if (Leaves)
        {
            _boardings.Leave(who);
            return;
        }

        Entity target = context.Get(RuleSubjectType.Target);
        if (!Vehicle.IsNone)
        {
            target = _names.Find(Vehicle);
        }

        Entity vehicle = _vehicles.FindVehicle(target);
        if (vehicle.IsNone)
        {
            return;
        }

        int seat = -1;
        if (Seat.Length > 0)
        {
            seat = _vehicles.Seats.FindSeat(vehicle, Seat);
            if (seat < 0)
            {
                return;
            }
        }

        _boardings.Enter(who, vehicle, seat, Runs);
    }
}

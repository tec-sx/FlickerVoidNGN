using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>
/// The condition "vehicleCondition": <c>{ "type": "vehicleCondition", "side": "front", "below": 0.66 }</c> holds when that side, or
/// the worst when none is named, is less sound than that.
/// </summary>
public sealed class VehicleWearCondition : Condition
{
    public const string Name = "vehicleCondition";

    private readonly VehicleTable _vehicles;
    private readonly VehicleSubject _subject;
    private readonly VehicleSideType _side;
    private readonly float _below;

    internal VehicleWearCondition(VehicleTable vehicles, VehicleSubject subject, VehicleSideType side, float below)
    {
        _vehicles = vehicles;
        _subject = subject;
        _side = side;
        _below = below;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity vehicle = _subject.Find(in context);
        return !vehicle.IsNone && _vehicles.Wear.GetCondition(vehicle, _side) < _below;
    }
}

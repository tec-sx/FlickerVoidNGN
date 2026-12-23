using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>
/// The lift a condition or an effect is about: the <c>elevator</c> of the <c>building</c> it names, else the one whose call button,
/// door or cab is the rule's target; and one of its stops, by the storey's name.
/// </summary>
internal readonly struct ElevatorSubject
{
    private readonly BuildingTable _buildings;
    private readonly EntityNames _names;
    private readonly EntityId _building;
    private readonly int _id;

    public ElevatorSubject(BuildingTable buildings, EntityNames names, FieldReader fields)
    {
        _buildings = buildings;
        _names = names;
        _building = fields.Id("building"u8);
        _id = fields.Int("elevator"u8, 0);
    }

    /// <summary>The lift, and the stop the target belongs to, or -1 when the rule names the lift itself; null when there is none.</summary>
    public Elevator? Find(in RuleContext context, out int stop)
    {
        Elevator? elevator;
        if (_building.IsNone)
        {
            _buildings.Elevators.TryFindStop(context.Target, out elevator, out stop);
            return elevator;
        }

        stop = -1;
        Entity building = _names.Find(_building);
        return _buildings.Elevators.Find(building, _id);
    }

    /// <summary>The stop at the storey of the name, or at the <c>top</c>, the <c>bottom</c>, or one <c>up</c> or <c>down</c> from the stop; -1 when there is none.</summary>
    public int FindStop(Elevator elevator, string storey, int from)
    {
        int last = elevator.StopCount - 1;
        switch (storey)
        {
            case "top":
                return last;
            case "bottom":
                return 0;
            case "up":
                return from < last ? from + 1 : -1;
            case "down":
                return from - 1;
            default:
                break;
        }

        BuildingPlan plan = _buildings.GetPlan(elevator.Building);
        int at = plan.FindStorey(storey);
        if (at < 0)
        {
            return -1;
        }

        return elevator.FindStop(plan.Storeys[at].Id);
    }
}

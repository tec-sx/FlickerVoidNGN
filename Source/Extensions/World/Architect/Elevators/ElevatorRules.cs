using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>Reads the condition <c>elevatorAt</c> and the effects <c>callElevator</c>, <c>rideElevator</c> and <c>enableElevator</c>.</summary>
internal sealed class ElevatorRules
{
    private readonly BuildingTable _buildings;
    private readonly EntityNames _names;
    private readonly TransformManager _transforms;

    public ElevatorRules(BuildingTable buildings, EntityNames names, TransformManager transforms)
    {
        _buildings = buildings;
        _names = names;
        _transforms = transforms;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition(ElevatorAtCondition.Name, ReadAt);
        rules.RegisterEffect("callElevator", ReadCall);
        rules.RegisterEffect("rideElevator", ReadRide);
        rules.RegisterEffect("enableElevator", ReadEnable);
    }

    private Condition ReadAt(FieldReader fields)
    {
        ElevatorSubject subject = new ElevatorSubject(_buildings, _names, fields);
        string storey = fields.Text("storey"u8, string.Empty);
        ElevatorAtCondition condition = new ElevatorAtCondition(subject, storey);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Effect ReadCall(FieldReader fields)
    {
        return Make(fields, ElevatorEffectType.Call, fields.Text("storey"u8, string.Empty));
    }

    private Effect ReadRide(FieldReader fields)
    {
        string to = fields.Text("to"u8, "up");
        return Make(fields, ElevatorEffectType.Ride, to);
    }

    private Effect ReadEnable(FieldReader fields)
    {
        ElevatorEffect effect = Make(fields, ElevatorEffectType.Enable, fields.Text("storey"u8, string.Empty));
        effect.On = fields.Switch("on"u8, true);
        return effect;
    }

    private ElevatorEffect Make(FieldReader fields, ElevatorEffectType type, string storey)
    {
        ElevatorSubject subject = new ElevatorSubject(_buildings, _names, fields);
        ElevatorEffect effect = new ElevatorEffect(_buildings, _transforms, subject, type);
        effect.Storey = storey;
        return effect;
    }
}

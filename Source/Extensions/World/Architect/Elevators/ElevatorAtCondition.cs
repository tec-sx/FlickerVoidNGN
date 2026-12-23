using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>
/// The condition "elevatorAt": <c>{ "type": "elevatorAt", "building": "...", "elevator": 50, "storey": "Ground" }</c>, true while the
/// cab stands at that stop; without a storey, at the stop whose button or door is the target.
/// </summary>
public sealed class ElevatorAtCondition : Condition
{
    public const string Name = "elevatorAt";

    private readonly ElevatorSubject _subject;
    private readonly string _storey;

    internal ElevatorAtCondition(ElevatorSubject subject, string storey)
    {
        _subject = subject;
        _storey = storey;
    }

    public override bool Evaluate(in RuleContext context)
    {
        int stop;
        Elevator? elevator = _subject.Find(in context, out stop);
        if (elevator is null)
        {
            return false;
        }

        if (_storey.Length > 0)
        {
            stop = _subject.FindStop(elevator, _storey, elevator.Stop);
        }

        return elevator.Phase != ElevatorPhaseType.Moving && elevator.Stop == stop;
    }
}

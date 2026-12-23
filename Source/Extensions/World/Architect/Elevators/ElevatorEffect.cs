using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>
/// The effects "callElevator" (<c>{ "type": "callElevator" }</c>: the lift comes to the stop whose button or door is the target, or to
/// the storey named), "rideElevator" (<c>{ "type": "rideElevator", "to": "Attic" }</c>, or top, bottom, up or down: the instigator takes
/// it there from that stop) and "enableElevator" (<c>{ "type": "enableElevator", "building": "...", "elevator": 50, "on": false }</c>,
/// with a storey for one stop alone). One about no lift does nothing.
/// </summary>
public sealed class ElevatorEffect : Effect
{
    private readonly BuildingTable _buildings;
    private readonly TransformManager _transforms;
    private readonly ElevatorSubject _subject;

    public readonly ElevatorEffectType Type;

    /// <summary>The storey it is about by its name, or top, bottom, up or down; empty for the target's own.</summary>
    public string Storey = string.Empty;
    public bool On = true;

    internal ElevatorEffect(BuildingTable buildings, TransformManager transforms, ElevatorSubject subject, ElevatorEffectType type)
    {
        _buildings = buildings;
        _transforms = transforms;
        _subject = subject;
        Type = type;
    }

    public override void Apply(in RuleContext context)
    {
        int from;
        Elevator? elevator = _subject.Find(in context, out from);
        if (elevator is null)
        {
            return;
        }

        ElevatorTable elevators = _buildings.Elevators;
        if (Type == ElevatorEffectType.Ride && from < 0)
        {
            from = FindNearest(elevator, context.Instigator);
        }

        int stop = from;
        if (Storey.Length > 0)
        {
            stop = _subject.FindStop(elevator, Storey, from);
        }

        if (Type == ElevatorEffectType.Enable && Storey.Length == 0)
        {
            elevator.SetEnabled(On);
            return;
        }

        if (stop < 0)
        {
            return;
        }

        switch (Type)
        {
            case ElevatorEffectType.Call:
                elevators.Call(elevator, stop);
                break;
            case ElevatorEffectType.Ride:
                elevators.Ride(elevator, context.Instigator, from, stop);
                break;
            default:
                elevator.SetStopEnabled(stop, On);
                break;
        }
    }

    // The stop on the storey somebody stands on.
    private int FindNearest(Elevator elevator, Entity who)
    {
        int nearest = -1;
        float least = float.MaxValue;
        if (who.IsNone || !_transforms.Has(who))
        {
            return nearest;
        }

        Vector3 place = _transforms.GetWorldPosition(who);
        for (int s = 0; s < elevator.StopCount; s++)
        {
            float off = MathF.Abs(elevator.GetStop(s).Landing.Y - place.Y);
            if (off < least)
            {
                least = off;
                nearest = s;
            }
        }

        return nearest;
    }
}

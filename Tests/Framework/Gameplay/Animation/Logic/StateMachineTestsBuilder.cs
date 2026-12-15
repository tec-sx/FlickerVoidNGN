using System;

using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Framework.Gameplay.Animation.Tests.Logic;

/// <summary>Makes the machines <see cref="StateMachine"/> is compiled from, playing into FullBody with the states named, and ones with a fault.</summary>
internal static class StateMachineTestsBuilder
{
    public static SetupMachine Machine(params string[] states)
    {
        SetupMachine machine = new() { Scope = "FullBody" };
        foreach (string state in states)
        {
            machine.States[state] = new SetupState();
        }

        return machine;
    }

    /// <summary>A machine of Idle and Walk naming what it doesn't have, as <paramref name="fault"/> says.</summary>
    public static SetupMachine WithFault(string fault)
    {
        SetupMachine machine = Machine("Idle", "Walk");
        switch (fault)
        {
            case "scope":
                machine.Scope = "Tail";
                break;
            case "states":
                machine.States.Clear();
                break;
            case "entry":
                machine.Entry = "Swim";
                break;
            case "group":
                machine.Groups["Ground"] = ["Idle", "Swim"];
                break;
            case "to":
                machine.Transitions.Add(new SetupTransition { From = "Idle", To = "Swim" });
                break;
            case "from":
                machine.Transitions.Add(new SetupTransition { From = "Swim", To = "Idle" });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(fault), fault, "No such fault.");
        }

        return machine;
    }
}

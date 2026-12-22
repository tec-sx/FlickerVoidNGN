using System;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>One thing that befell an action this frame, in a list the Action Manager fills as the frame begins.</summary>
public readonly struct ActionEvent : IEquatable<ActionEvent>
{
    public readonly Tag Action;
    public readonly ActionPhaseType Phase;

    public ActionEvent(Tag action, ActionPhaseType phase)
    {
        Action = action;
        Phase = phase;
    }

    public bool Equals(ActionEvent other)
    {
        return Action == other.Action && Phase == other.Phase;
    }

    public override bool Equals(object? obj)
    {
        return obj is ActionEvent && Equals((ActionEvent)obj);
    }

    public override int GetHashCode()
    {
        return (Action.Index * 8) + (int)Phase;
    }
}

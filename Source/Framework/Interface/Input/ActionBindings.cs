using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>An action of an input map: its tag, how long it is held before it counts as held (none: 0), and what drives it.</summary>
public sealed class ActionBindings
{
    public readonly Tag Action;

    /// <summary>Seconds it is down before it is held; a release before then is a tap.</summary>
    public float Hold;

    public readonly List<InputBinding> Bindings;

    public ActionBindings(Tag action, float hold)
    {
        Action = action;
        Hold = hold;
        Bindings = new List<InputBinding>();
    }

    public ActionBindings Copy()
    {
        ActionBindings copy = new ActionBindings(Action, Hold);
        copy.Bindings.AddRange(Bindings);
        return copy;
    }

    /// <summary>Whether both have the same bindings in the same order.</summary>
    public bool IsBoundAs(ActionBindings other)
    {
        if (Bindings.Count != other.Bindings.Count)
        {
            return false;
        }

        for (int i = 0; i < Bindings.Count; i++)
        {
            if (Bindings[i] != other.Bindings[i])
            {
                return false;
            }
        }

        return true;
    }
}

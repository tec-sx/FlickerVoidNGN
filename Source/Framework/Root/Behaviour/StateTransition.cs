using Straylight.Framework.Rules;

namespace Straylight.Framework.Behaviour;

/// <summary>A way out of a state: what it waits for, the conditions that must hold then, and the state it goes to.</summary>
public readonly struct StateTransition
{
    /// <summary>The target that starts the tree again from its top.</summary>
    public const int ToTop = -1;

    /// <summary>The target that ends the tree.</summary>
    public const int ToEnd = -2;

    /// <summary>The state gone to, by number in its tree, or <see cref="ToTop"/> or <see cref="ToEnd"/>.</summary>
    public readonly int To;
    public readonly TransitionTriggerType Trigger;

    /// <summary>The signal listened for, with every signal under it.</summary>
    public readonly Tag Signal;
    public readonly ConditionSet Conditions;

    public StateTransition(int to, TransitionTriggerType trigger, Tag signal, ConditionSet conditions)
    {
        To = to;
        Trigger = trigger;
        Signal = signal;
        Conditions = conditions;
    }
}

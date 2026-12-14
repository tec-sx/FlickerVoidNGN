using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// An arrow of a setup's machine: from a state, a group of states or any state, to a state, taken once all its conditions have held
/// for <see cref="HeldFor"/> seconds; the highest priority goes first, then the file's order.
/// </summary>
public sealed class SetupTransition
{
    /// <summary>The state or group it leaves; empty leaves any state.</summary>
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    /// <summary>The engine's conditions, over the character's parameters, tags and state as well as the game's facts; all must hold.</summary>
    public List<Condition> Conditions { get; set; } = [];

    public float HeldFor { get; set; }

    /// <summary>The seconds of the cross-fade into the state it enters.</summary>
    public float Blend { get; set; } = 0.2f;

    public FadeCurve Curve { get; set; }

    public TransitionSync Sync { get; set; }

    public int Priority { get; set; }
}

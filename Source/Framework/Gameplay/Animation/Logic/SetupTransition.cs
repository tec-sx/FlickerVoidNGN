using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// An arrow of a setup's machine: from a state, a group of states or any state, to a state, taken once all its conditions have held
/// for <see cref="HeldFor"/> seconds; the highest priority goes first, then the file's order.
/// </summary>
public sealed class SetupTransition : IAnimationData
{
    /// <summary>The state or group it leaves; empty leaves any state.</summary>
    public string From = "";

    public string To = "";

    /// <summary>The animation's conditions, over the character's parameters, tags and state, and the rules' own; all must hold.</summary>
    public List<AnimationCondition> Conditions = new List<AnimationCondition>();

    public float HeldFor;

    /// <summary>The seconds of the cross-fade into the state it enters.</summary>
    public float Blend = 0.2f;

    public FadeCurve Curve;

    public TransitionSync Sync;

    public int Priority;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadString(data, "from", From);
        To = reader.ReadString(data, "to", To);
        Conditions = reader.ReadConditions(data, "conditions", Conditions);
        HeldFor = reader.ReadFloat(data, "heldFor", HeldFor);
        Blend = reader.ReadFloat(data, "blend", Blend);
        Curve = reader.ReadEnum(data, "curve", Curve);
        Sync = reader.ReadEnum(data, "sync", Sync);
        Priority = reader.ReadInt(data, "priority", Priority);
    }
}

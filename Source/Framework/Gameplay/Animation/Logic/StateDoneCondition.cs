namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>What the state plays has played to its end, as a one-shot use or a sit down does: <c>{ "type": "stateDone" }</c>.</summary>
public sealed class StateDoneCondition : AnimationCondition
{
    public override bool Evaluate(IAnimationView view)
    {
        return view.IsStateDone;
    }
}

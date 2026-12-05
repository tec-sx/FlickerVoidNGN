using FlickerVoid.Engine.Gameplay.Conditions;

namespace FlickerVoid.Engine.Animation.Logic;

/// <summary>What the state plays has played to its end, as a one-shot use or a sit down does.</summary>
public sealed class StateDoneCondition : Condition
{
    public override string Describe() => "done";

    protected override bool Evaluate(ConditionContext context)
    {
        IAnimationView? view = context.GetService<IAnimationView>();
        return view is not null && view.IsStateDone;
    }
}

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>One of the game's rules' conditions (a fact, a tag on someone) in a machine's transition, asked about the character.</summary>
public sealed class RuleCondition : AnimationCondition
{
    public readonly Condition Condition;

    public RuleCondition(Condition condition)
    {
        Condition = condition;
    }

    public override bool Evaluate(IAnimationView view)
    {
        RuleContext context = view.Rules;
        return Condition.Evaluate(in context);
    }
}

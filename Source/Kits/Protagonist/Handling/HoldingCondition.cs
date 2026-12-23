using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>The condition "holding": the instigator has something in hand, or the prop of the <c>entity</c> named.</summary>
internal sealed class HoldingCondition : Condition
{
    public const string Name = "holding";

    private readonly Hands _hands;
    private readonly EntityNames _names;
    private readonly RuleSubjectType _on;
    private readonly EntityId _prop;

    public HoldingCondition(Hands hands, EntityNames names, RuleSubjectType on, EntityId prop)
    {
        _hands = hands;
        _names = names;
        _on = on;
        _prop = prop;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity who = context.Get(_on);
        Entity held = _hands.GetHeld(who);
        if (held.IsNone || _prop.IsNone)
        {
            return !held.IsNone;
        }

        return held == _names.Find(_prop);
    }
}

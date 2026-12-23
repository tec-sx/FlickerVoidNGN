using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>
/// The condition "canHandle": the target, or the prop of the <c>entity</c> named, is in nobody's hands and could be carried, or dragged
/// (<c>"by": "drag"</c>), or it is carried by the instigator and so can be thrown (<c>"by": "throw"</c>).
/// </summary>
internal sealed class CanHandleCondition : Condition
{
    public const string Name = "canHandle";

    public static readonly string[] Ways = new string[] { "carry", "drag", "throw" };

    private readonly Hands _hands;
    private readonly PropTable _props;
    private readonly EntityNames _names;
    private readonly EntityId _prop;
    private readonly int _by;

    public CanHandleCondition(Hands hands, PropTable props, EntityNames names, EntityId prop, int by)
    {
        _hands = hands;
        _props = props;
        _names = names;
        _prop = prop;
        _by = by;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity named = context.Target;
        if (!_prop.IsNone)
        {
            named = _names.Find(_prop);
        }

        Entity prop = _props.FindProp(named);
        if (prop.IsNone)
        {
            return false;
        }

        Entity holder = _props.Holds.GetHolder(prop);
        if (_by == 2)
        {
            return holder == context.Instigator && _props.Holds.GetMode(holder) == HoldModeType.Carry;
        }

        if (!holder.IsNone)
        {
            return false;
        }

        if (_by == 0)
        {
            return _hands.CanCarry(prop);
        }

        return _hands.CanDrag(prop);
    }
}

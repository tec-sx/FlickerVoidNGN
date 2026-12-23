using System.Numerics;
using Straylight.Extensions.Props;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>
/// The effects "pickUpProp", "dragProp", "putDown" and "throwAt": the instigator takes the target, or the prop of the <c>entity</c>
/// named; puts what is held down, at the <c>at</c> named when it is in reach; throws it there.
/// </summary>
internal sealed class HandleEffect : Effect
{
    private readonly Hands _hands;
    private readonly PropTable _props;
    private readonly EntityNames _names;
    private readonly TransformManager _transforms;
    private readonly HandleEffectType _type;

    public EntityId Prop;
    public EntityId At;

    public HandleEffect(Hands hands, PropTable props, EntityNames names, TransformManager transforms, HandleEffectType type)
    {
        _hands = hands;
        _props = props;
        _names = names;
        _transforms = transforms;
        _type = type;
    }

    public override void Apply(in RuleContext context)
    {
        Entity who = context.Instigator;
        if (who.IsNone)
        {
            return;
        }

        Entity place = context.Target;
        if (!At.IsNone)
        {
            place = _names.Find(At);
        }

        if (_type == HandleEffectType.PutDown)
        {
            if (At.IsNone || place.IsNone || !_hands.PutAt(who, _transforms.GetWorldPosition(place)))
            {
                _hands.PutDown(who);
            }

            return;
        }

        if (_type == HandleEffectType.Throw)
        {
            if (!place.IsNone)
            {
                Vector3 point = _transforms.GetWorldPosition(place);
                _hands.Throw(who, point);
            }

            return;
        }

        Entity named = context.Target;
        if (!Prop.IsNone)
        {
            named = _names.Find(Prop);
        }

        Entity prop = _props.FindProp(named);
        if (prop.IsNone)
        {
            return;
        }

        if (_type == HandleEffectType.PickUp)
        {
            _hands.PickUp(who, prop);
        }
        else
        {
            _hands.Drag(who, prop);
        }
    }
}

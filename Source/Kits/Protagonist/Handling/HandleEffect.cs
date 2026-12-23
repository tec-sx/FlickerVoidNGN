using System;
using System.Numerics;
using Straylight.Extensions.Props;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>
/// The effects "pickUpProp", "dragProp", "putDown", "throwAt" and "turnHeld": the instigator takes the target, or the prop of the
/// <c>entity</c> named; puts what is held down, at the <c>at</c> named or where they aim when that is in reach; throws it there, or
/// ahead when they aim nowhere; turns it by <c>degrees</c>.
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
    public float Degrees;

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

        if (_type == HandleEffectType.Turn)
        {
            _hands.Turn(who, Degrees * MathF.PI / 180);
            return;
        }

        if (_type == HandleEffectType.PutDown || _type == HandleEffectType.Throw)
        {
            LetGo(who);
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

    private void LetGo(Entity who)
    {
        Entity place = _names.Find(At);
        Vector3 point;
        bool hasPoint = _hands.TryGetAim(who, out point);
        if (!At.IsNone)
        {
            hasPoint = !place.IsNone;
        }

        if (!At.IsNone && hasPoint)
        {
            point = _transforms.GetWorldPosition(place);
        }

        if (_type == HandleEffectType.PutDown)
        {
            if (!hasPoint || !_hands.PutAt(who, point))
            {
                _hands.PutDown(who);
            }
        }
        else if (hasPoint)
        {
            _hands.Throw(who, point);
        }
        else if (At.IsNone)
        {
            _hands.Throw(who);
        }
    }
}

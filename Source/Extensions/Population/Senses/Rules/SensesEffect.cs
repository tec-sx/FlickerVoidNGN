using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>
/// The effects of the senses, each about the instigator and the target of its rule: <c>noise</c> (made at the target by the
/// instigator), <c>showMark</c> (the instigator is seen to do it to the target), <c>tell</c> (the instigator tells a listener of the
/// target), <c>touch</c> (the target feels the instigator), <c>inform</c> and <c>forget</c> (the instigator, of the target),
/// <c>holdSenses</c> and <c>setAcuity</c>. One about somebody with no senses does nothing.
/// </summary>
internal sealed class SensesEffect : Effect
{
    private readonly SensesExtension _senses;
    private readonly Game _game;
    private readonly SensesEffectType _type;

    /// <summary>The noise's kind, the mark or who holds.</summary>
    public Tag Tag;

    /// <summary>The noise's loudness, the seconds a mark is shown, or how keen the eyes are.</summary>
    public float Amount;

    /// <summary>How keen the ears are.</summary>
    public float Hearing;
    public EntityId Listener;
    public AwarenessType Stage;

    /// <summary>Known, forgets all, or held.</summary>
    public bool Switch;

    public SensesEffect(SensesExtension senses, Game game, SensesEffectType type)
    {
        _senses = senses;
        _game = game;
        _type = type;
    }

    public override void Apply(in RuleContext context)
    {
        AwarenessTable awareness = _senses.Awareness;
        Entity instigator = context.Instigator;
        Entity target = context.Target;
        switch (_type)
        {
            case SensesEffectType.Noise:
                MakeNoise(instigator, target);
                return;
            case SensesEffectType.ShowMark:
                _senses.Marks.Show(instigator, Tag, target, Amount);
                return;
            case SensesEffectType.HoldSenses:
                _senses.Hold(Tag, Switch);
                return;
            case SensesEffectType.Touch:
                if (awareness.Has(target) && _game.Transforms.Has(instigator))
                {
                    awareness.Touch(target, instigator);
                }

                return;
        }

        if (!awareness.Has(instigator))
        {
            return;
        }

        switch (_type)
        {
            case SensesEffectType.Tell:
                Entity listener = _game.Names.Find(Listener);
                awareness.Tell(instigator, listener, target);
                return;
            case SensesEffectType.Inform:
                if (_game.Transforms.Has(target))
                {
                    Vector3 place = _game.Transforms.GetWorldPosition(target);
                    awareness.Inform(instigator, target, place, Stage, Switch);
                }

                return;
            case SensesEffectType.Forget:
                if (Switch)
                {
                    awareness.ForgetAll(instigator);
                }
                else
                {
                    awareness.Forget(instigator, target);
                }

                return;
            case SensesEffectType.SetAcuity:
                awareness.SetAcuity(instigator, Amount, Hearing);
                return;
        }
    }

    private void MakeNoise(Entity instigator, Entity target)
    {
        Entity at = target;
        if (at.IsNone || !_game.Transforms.Has(at))
        {
            at = instigator;
        }

        if (_game.Transforms.Has(at))
        {
            Vector3 place = _game.Transforms.GetWorldPosition(at);
            _game.Navigation.Perception.MakeNoise(place, Amount, instigator, Tag);
        }
    }
}

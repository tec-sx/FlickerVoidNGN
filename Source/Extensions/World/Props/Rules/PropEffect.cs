using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>An effect on the prop that is the target or the entity named; one that is no prop is left alone.</summary>
public sealed class PropEffect : Effect
{
    private readonly PropTable _props;
    private readonly TransformManager _transforms;
    private readonly PropSubject _subject;

    public readonly PropEffectType Type;

    /// <summary>The part it opens or shuts; empty for the one the target is, or the first that moves.</summary>
    public string Part = string.Empty;

    /// <summary>Open or on, shut or off; null for the other of what it is.</summary>
    public bool? On;

    /// <summary>The variant and the wear it takes; null leaves each as it is.</summary>
    public string? Variant;
    public float? Wear;

    /// <summary>How fast the blow is that breaks it, or the speed a push gives it.</summary>
    public float Speed;
    public Vector3 Velocity;

    internal PropEffect(PropTable props, TransformManager transforms, PropSubject subject, PropEffectType type)
    {
        _props = props;
        _transforms = transforms;
        _subject = subject;
        Type = type;
    }

    public override void Apply(in RuleContext context)
    {
        Entity prop = _subject.Find(in context);
        if (prop.IsNone)
        {
            return;
        }

        switch (Type)
        {
            case PropEffectType.OpenPart:
                Open(prop, in context);
                break;
            case PropEffectType.Switch:
                bool isOn = (_props.GetFlags(prop) & PropFlags.On) != 0;
                _props.SetOn(prop, On.GetValueOrDefault(!isOn), context.Instigator);
                break;
            case PropEffectType.Break:
                Vector3 point = _transforms.GetWorldPosition(prop);
                _props.Break(prop, point, Speed, context.Instigator);
                break;
            case PropEffectType.Mend:
                _props.Mend(prop);
                break;
            case PropEffectType.Loosen:
                _props.SetBody(prop, PropBodyType.Loose);
                break;
            case PropEffectType.Ignite:
                _props.Elements.Ignite(prop, context.Instigator);
                break;
            case PropEffectType.Extinguish:
                _props.Elements.Extinguish(prop, context.Instigator);
                break;
            case PropEffectType.Dry:
                _props.Elements.Dry(prop);
                break;
            case PropEffectType.SetLook:
                SetLook(prop);
                break;
            case PropEffectType.Push:
                _props.Push(prop, Velocity);
                break;
            default:
                _props.Pieces.Clear(prop);
                break;
        }
    }

    private void Open(Entity prop, in RuleContext context)
    {
        int part;
        if (Part.Length > 0)
        {
            part = _props.Parts.Find(prop, Part);
        }
        else
        {
            Entity named = _subject.FindEntity(in context);
            part = _props.Parts.FindPart(named);
            if (part < 0)
            {
                part = _props.Parts.FindFirst(prop);
            }
        }

        if (part >= 0)
        {
            bool isOpen = _props.Parts.IsOpen(prop, part);
            _props.Parts.Open(prop, part, On.GetValueOrDefault(!isOpen), context.Instigator);
        }
    }

    private void SetLook(Entity prop)
    {
        if (Variant is not null)
        {
            _props.SetVariant(prop, Variant);
        }

        if (Wear.HasValue)
        {
            _props.SetWear(prop, Wear.Value);
        }
    }
}

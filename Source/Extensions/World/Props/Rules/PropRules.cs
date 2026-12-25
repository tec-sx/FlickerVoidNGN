using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>
/// Reads the conditions and effects of props: <c>propState</c>, <c>partOpen</c> and <c>propMatter</c>; <c>openPart</c>,
/// <c>switchProp</c>, <c>breakProp</c>, <c>mendProp</c>, <c>loosenProp</c>, <c>igniteProp</c>, <c>extinguishProp</c>, <c>dryProp</c>,
/// <c>setPropLook</c>, <c>clearPieces</c> and <c>pushProp</c>; for sitting the conditions <c>seatFree</c> and <c>sits</c> and the effects
/// <c>sit</c> and <c>standUp</c>.
/// </summary>
internal sealed class PropRules
{
    private static readonly string[] StateNames = new string[] { "on", "broken", "burning", "burnt", "wet", "held", "loose", "afloat", "seated" };

    private static readonly PropFlags[] States = new PropFlags[]
    {
        PropFlags.On, PropFlags.Broken, PropFlags.Burning, PropFlags.Burnt, PropFlags.Wet, PropFlags.Held, PropFlags.Loose, PropFlags.Afloat, PropFlags.Seated,
    };

    private readonly PropTable _props;
    private readonly EntityNames _names;
    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;

    public PropRules(PropTable props, EntityNames names, TransformManager transforms, TagRegistry tags)
    {
        _props = props;
        _names = names;
        _transforms = transforms;
        _tags = tags;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition(PropStateCondition.Name, ReadState);
        rules.RegisterCondition(PropPartCondition.Name, ReadPart);
        rules.RegisterCondition(PropMatterCondition.Name, ReadMatter);
        rules.RegisterEffect("openPart", ReadOpen);
        rules.RegisterEffect("switchProp", ReadSwitch);
        rules.RegisterEffect("breakProp", ReadBreak);
        rules.RegisterEffect("mendProp", ReadMend);
        rules.RegisterEffect("loosenProp", ReadLoosen);
        rules.RegisterEffect("igniteProp", ReadIgnite);
        rules.RegisterEffect("extinguishProp", ReadExtinguish);
        rules.RegisterEffect("dryProp", ReadDry);
        rules.RegisterEffect("setPropLook", ReadLook);
        rules.RegisterEffect("clearPieces", ReadClear);
        rules.RegisterEffect("pushProp", ReadPush);
        rules.RegisterCondition(SeatCondition.FreeName, ReadSeatFree);
        rules.RegisterCondition(SeatCondition.SitsName, ReadSits);
        rules.RegisterEffect("sit", ReadSit);
        rules.RegisterEffect("standUp", ReadStandUp);
    }

    /// <summary>The state trees' task <c>sit</c>.</summary>
    public BehaviourTask ReadSitTask(FieldReader fields)
    {
        SeatAsk ask = SeatAsk.Read(_props, _names, _transforms, _tags, fields);
        bool run = fields.Switch("run"u8, false);
        bool atOnce = fields.Switch("atOnce"u8, false);
        return new SitTask(_props, ask, run, atOnce);
    }

    private Condition ReadState(FieldReader fields)
    {
        PropSubject subject = new PropSubject(_props, _names, fields);
        int state = fields.Word("is"u8, StateNames, 0);
        PropStateCondition condition = new PropStateCondition(_props, subject, States[state]);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadPart(FieldReader fields)
    {
        PropSubject subject = new PropSubject(_props, _names, fields);
        string part = fields.Text("part"u8, string.Empty);
        PropPartCondition condition = new PropPartCondition(_props, subject, part);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadMatter(FieldReader fields)
    {
        PropSubject subject = new PropSubject(_props, _names, fields);
        string matter = fields.Text("is"u8, string.Empty);
        if (_props.Matter.Find(matter) < 0)
        {
            fields.Tell("is"u8, "names no matter of the matter table.");
        }

        PropMatterCondition condition = new PropMatterCondition(_props, subject, matter);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Effect ReadOpen(FieldReader fields)
    {
        PropEffect effect = Make(fields, PropEffectType.OpenPart);
        effect.Part = fields.Text("part"u8, string.Empty);
        effect.On = ReadChoice(fields, "open"u8);
        return effect;
    }

    private Effect ReadSwitch(FieldReader fields)
    {
        PropEffect effect = Make(fields, PropEffectType.Switch);
        effect.On = ReadChoice(fields, "on"u8);
        return effect;
    }

    private Effect ReadBreak(FieldReader fields)
    {
        PropEffect effect = Make(fields, PropEffectType.Break);
        effect.Speed = fields.Number("speed"u8, 3, 0, 50);
        return effect;
    }

    private Effect ReadMend(FieldReader fields)
    {
        return Make(fields, PropEffectType.Mend);
    }

    private Effect ReadLoosen(FieldReader fields)
    {
        return Make(fields, PropEffectType.Loosen);
    }

    private Effect ReadIgnite(FieldReader fields)
    {
        return Make(fields, PropEffectType.Ignite);
    }

    private Effect ReadExtinguish(FieldReader fields)
    {
        return Make(fields, PropEffectType.Extinguish);
    }

    private Effect ReadDry(FieldReader fields)
    {
        return Make(fields, PropEffectType.Dry);
    }

    private Effect ReadLook(FieldReader fields)
    {
        PropEffect effect = Make(fields, PropEffectType.SetLook);
        JsonElement value;
        if (fields.TryGet("variant"u8, out value))
        {
            effect.Variant = fields.Text("variant"u8, string.Empty);
        }

        if (fields.TryGet("wear"u8, out value))
        {
            effect.Wear = fields.Number("wear"u8, 0, 0, 1);
        }

        return effect;
    }

    private Effect ReadClear(FieldReader fields)
    {
        return Make(fields, PropEffectType.ClearPieces);
    }

    private Effect ReadPush(FieldReader fields)
    {
        PropEffect effect = Make(fields, PropEffectType.Push);
        effect.Velocity = fields.Vector("velocity"u8, Vector3.UnitY);
        return effect;
    }

    private Condition ReadSeatFree(FieldReader fields)
    {
        SeatAsk ask = SeatAsk.Read(_props, _names, _transforms, _tags, fields);
        SeatCondition condition = new SeatCondition(_props, ask, RuleSubjectType.Instigator, true);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadSits(FieldReader fields)
    {
        RuleSubjectType on = fields.Subject(RuleSubjectType.Instigator);
        SeatCondition condition = new SeatCondition(_props, default(SeatAsk), on, false);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Effect ReadSit(FieldReader fields)
    {
        SeatAsk ask = SeatAsk.Read(_props, _names, _transforms, _tags, fields);
        bool run = fields.Switch("run"u8, false);
        return new SeatEffect(_props, ask, run, true);
    }

    private Effect ReadStandUp(FieldReader fields)
    {
        return new SeatEffect(_props, default(SeatAsk), false, false);
    }

    private static bool? ReadChoice(FieldReader fields, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (!fields.TryGet(name, out value))
        {
            return null;
        }

        return fields.Switch(name, false);
    }

    private PropEffect Make(FieldReader fields, PropEffectType type)
    {
        PropSubject subject = new PropSubject(_props, _names, fields);
        return new PropEffect(_props, _transforms, subject, type);
    }
}

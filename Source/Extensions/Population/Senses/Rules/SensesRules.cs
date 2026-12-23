using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>
/// Reads what rules and state trees know of the senses: the conditions <c>aware</c>, <c>witnessed</c>, <c>unnoticed</c> and
/// <c>lit</c>, the effects of <see cref="SensesEffect"/> and the task <c>pickSearchPoint</c>.
/// </summary>
internal sealed class SensesRules
{
    private static readonly string[] StageNames = new string[] { "none", "curious", "suspicious", "sure" };
    private static readonly string[] SenseNames = new string[] { "", "sight", "hearing", "smell", "touch", "told" };

    private readonly SensesExtension _senses;
    private readonly Game _game;

    public SensesRules(SensesExtension senses, Game game)
    {
        _senses = senses;
        _game = game;
    }

    public void Register()
    {
        RuleTypes rules = _game.Rules;
        rules.RegisterCondition("aware", ReadAware);
        rules.RegisterCondition("witnessed", ReadWitnessed);
        rules.RegisterCondition("unnoticed", ReadUnnoticed);
        rules.RegisterCondition("lit", ReadLit);
        rules.SetEntity("aware", "who");
        rules.SetEntity("witnessed", "who");
        rules.RegisterEffect("noise", ReadNoise);
        rules.RegisterEffect("showMark", ReadShowMark);
        rules.RegisterEffect("tell", ReadTell);
        rules.RegisterEffect("touch", ReadTouch);
        rules.RegisterEffect("inform", ReadInform);
        rules.RegisterEffect("forget", ReadForget);
        rules.RegisterEffect("holdSenses", ReadHold);
        rules.RegisterEffect("setAcuity", ReadSetAcuity);
        rules.SetEntity("tell", "listener");
        rules.SetTag("aware", "of");
        rules.SetTag("witnessed", "of");
        rules.SetTag("witnessed", "mark");
        rules.SetTag("unnoticed", "by");
        rules.SetTag("noise", "kind");
        rules.SetTag("showMark", "mark");
        _game.Behaviour.Tasks.Register("pickSearchPoint", ReadPickSearchPoint);
    }

    private Condition ReadAware(FieldReader fields)
    {
        MindCondition condition = ReadMind(fields);
        condition.AtLeast = (AwarenessType)fields.Word("atLeast"u8, StageNames, (int)AwarenessType.Curious);
        int sense = fields.Word("sense"u8, SenseNames, 0);
        if (sense > 0)
        {
            condition.Sense = (SenseType)(sense - 1);
        }

        condition.Known = fields.Switch("known"u8, false);
        return condition;
    }

    private Condition ReadWitnessed(FieldReader fields)
    {
        MindCondition condition = ReadMind(fields);
        condition.Mark = ReadTag(fields);
        return condition;
    }

    private MindCondition ReadMind(FieldReader fields)
    {
        MindCondition condition = new MindCondition(_senses.Awareness, _game.Names, _game.Tags);
        condition.Who = fields.Id("who"u8);
        condition.Of = fields.KnownTag("of"u8, _game.Tags);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Tag ReadTag(FieldReader fields)
    {
        Tag mark = fields.KnownTag("mark"u8, _game.Tags);
        if (mark.IsNone)
        {
            fields.Tell("mark"u8, "names no mark.");
        }

        return mark;
    }

    private Condition ReadUnnoticed(FieldReader fields)
    {
        UnnoticedCondition condition = new UnnoticedCondition(_senses.Awareness);
        condition.On = fields.Subject(RuleSubjectType.Instigator);
        condition.Below = (AwarenessType)fields.Word("below"u8, StageNames, (int)AwarenessType.Curious);
        condition.By = fields.KnownTag("by"u8, _game.Tags);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Condition ReadLit(FieldReader fields)
    {
        LitCondition condition = new LitCondition(_senses.Subjects);
        condition.On = fields.Subject(RuleSubjectType.Instigator);
        condition.AtLeast = fields.Number("atLeast"u8, 0.3f, 0, 1);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private SensesEffect Make(SensesEffectType type)
    {
        return new SensesEffect(_senses, _game, type);
    }

    private Effect ReadNoise(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.Noise);
        effect.Tag = fields.KnownTag("kind"u8, _game.Tags);
        effect.Amount = fields.Number("loudness"u8, 1, 0, 20);
        return effect;
    }

    private Effect ReadShowMark(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.ShowMark);
        effect.Tag = ReadTag(fields);
        effect.Amount = fields.Number("seconds"u8, 2, 0.1f, 600);
        return effect;
    }

    private Effect ReadTell(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.Tell);
        effect.Listener = fields.Id("listener"u8);
        if (effect.Listener.IsNone)
        {
            fields.Tell("listener"u8, "names nobody.");
        }

        return effect;
    }

    private Effect ReadTouch(FieldReader fields)
    {
        return Make(SensesEffectType.Touch);
    }

    private Effect ReadInform(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.Inform);
        effect.Stage = (AwarenessType)fields.Word("stage"u8, StageNames, (int)AwarenessType.Suspicious);
        effect.Switch = fields.Switch("known"u8, false);
        return effect;
    }

    private Effect ReadForget(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.Forget);
        effect.Switch = fields.Switch("all"u8, false);
        return effect;
    }

    private Effect ReadHold(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.HoldSenses);
        effect.Tag = fields.Tag("reason"u8, _game.Tags);
        effect.Switch = fields.Switch("held"u8, true);
        return effect;
    }

    private Effect ReadSetAcuity(FieldReader fields)
    {
        SensesEffect effect = Make(SensesEffectType.SetAcuity);
        effect.Amount = fields.Number("sight"u8, 1, 0, 4);
        effect.Hearing = fields.Number("hearing"u8, 1, 0, 4);
        return effect;
    }

    private BehaviourTask ReadPickSearchPoint(FieldReader fields)
    {
        return PickSearchPointTask.Read(_senses.Awareness, _game, fields);
    }
}

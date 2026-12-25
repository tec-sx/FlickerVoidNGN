using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>Reads the acts' conditions <c>canAct</c> and <c>inAct</c>, their effects <c>startAct</c>, <c>endAct</c>, <c>leaveAct</c> and <c>joinAct</c>, and the state trees' task <c>act</c>.</summary>
internal sealed class ActRules
{
    private static readonly string[] States = new string[] { "any", "approach", "enter", "hold", "leave" };

    private readonly Game _game;
    private readonly ActTable _acts;

    public ActRules(Game game, ActTable acts)
    {
        _game = game;
        _acts = acts;
    }

    public void Register()
    {
        RuleTypes rules = _game.Rules;
        rules.RegisterCondition(ActCondition.CanName, ReadCan);
        rules.RegisterCondition(ActCondition.InName, ReadIn);
        rules.RegisterEffect("startAct", ReadStart);
        rules.RegisterEffect("endAct", ReadEnd);
        rules.RegisterEffect("leaveAct", ReadLeave);
        rules.RegisterEffect("joinAct", ReadJoin);
        _game.Behaviour.Tasks.Register(ActTask.Name, ReadTask);
    }

    private Condition ReadCan(FieldReader fields)
    {
        ActCast cast = new ActCast(fields, _game.Names);
        LocalizedText failureText = fields.Localized("failureText"u8);
        return new ActCondition(_acts, cast, failureText);
    }

    private Condition ReadIn(FieldReader fields)
    {
        ActCast cast = new ActCast(fields, _game.Names);
        RuleSubjectType on = fields.Subject(RuleSubjectType.Instigator);
        ActStateType state = (ActStateType)fields.Word("state"u8, States, 0);
        LocalizedText failureText = fields.Localized("failureText"u8);
        return new ActCondition(_acts, cast, on, state, failureText);
    }

    private Effect ReadStart(FieldReader fields)
    {
        ActCast cast = new ActCast(fields, _game.Names);
        return new ActEffect(_acts, cast, ActEffectType.Start, RuleSubjectType.Instigator, string.Empty);
    }

    private Effect ReadEnd(FieldReader fields)
    {
        return ReadOnSubject(fields, ActEffectType.End, RuleSubjectType.Instigator);
    }

    private Effect ReadLeave(FieldReader fields)
    {
        return ReadOnSubject(fields, ActEffectType.Leave, RuleSubjectType.Instigator);
    }

    private Effect ReadJoin(FieldReader fields)
    {
        return ReadOnSubject(fields, ActEffectType.Join, RuleSubjectType.Target);
    }

    private ActEffect ReadOnSubject(FieldReader fields, ActEffectType type, RuleSubjectType fallback)
    {
        ActCast cast = new ActCast(fields, _game.Names);
        RuleSubjectType on = fields.Subject(fallback);
        string role = string.Empty;
        if (type == ActEffectType.Join)
        {
            role = fields.Text("role"u8, string.Empty);
        }

        return new ActEffect(_acts, cast, type, on, role);
    }

    private BehaviourTask ReadTask(FieldReader fields)
    {
        return new ActTask(_acts, new ActCast(fields, _game.Names));
    }
}

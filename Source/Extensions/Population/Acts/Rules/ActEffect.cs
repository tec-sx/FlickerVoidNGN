using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>
/// The effects "startAct", which has the instigator start an act with the target; "endAct", which ends the one the subject is in;
/// "leaveAct", which has the subject leave it by their role's rule; and "joinAct", which has the other of the two take the role named in
/// the act the subject is in.
/// </summary>
internal sealed class ActEffect : Effect
{
    private readonly ActTable _acts;
    private readonly ActCast _cast;
    private readonly ActEffectType _type;
    private readonly RuleSubjectType _on;
    private readonly string _role;

    public ActEffect(ActTable acts, ActCast cast, ActEffectType type, RuleSubjectType on, string role)
    {
        _acts = acts;
        _cast = cast;
        _type = type;
        _on = on;
        _role = role;
    }

    public override void Apply(in RuleContext context)
    {
        if (_type == ActEffectType.Start)
        {
            _acts.Start(_cast.Act, context.Instigator, context.Target, _cast.Find(in context));
            return;
        }

        Entity who = context.Get(_on);
        int run;
        int role;
        if (_type == ActEffectType.Leave)
        {
            _acts.Leave(who);
        }
        else if (_acts.TryFindRun(who, out run, out role))
        {
            if (_type == ActEffectType.End)
            {
                _acts.End(run);
            }
            else
            {
                Entity joins = context.Get(_on == RuleSubjectType.Target ? RuleSubjectType.Instigator : RuleSubjectType.Target);
                _acts.Join(run, _role, joins);
            }
        }
    }
}

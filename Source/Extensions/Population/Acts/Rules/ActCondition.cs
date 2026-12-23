using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>
/// The conditions "canAct": <c>{ "type": "canAct", "act": "Acts/Handover.slact" }</c>, whether the instigator could start it with the
/// target now; and "inAct": <c>{ "type": "inAct", "act": "Acts/Dance.slact", "state": "hold", "on": "target" }</c>, whether somebody is
/// in the act, or in any when none is named.
/// </summary>
internal sealed class ActCondition : Condition
{
    public const string CanName = "canAct";
    public const string InName = "inAct";

    private readonly ActTable _acts;
    private readonly ActCast _cast;
    private readonly RuleSubjectType _on;
    private readonly ActStateType _state;
    private readonly bool _isIn;

    public ActCondition(ActTable acts, ActCast cast)
    {
        _acts = acts;
        _cast = cast;
    }

    public ActCondition(ActTable acts, ActCast cast, RuleSubjectType on, ActStateType state)
        : this(acts, cast)
    {
        _on = on;
        _state = state;
        _isIn = true;
    }

    public override bool Evaluate(in RuleContext context)
    {
        if (!_isIn)
        {
            ActRefusal why;
            return _acts.CanStart(_cast.Act, context.Instigator, context.Target, _cast.Find(in context), out why);
        }

        int run;
        int role;
        Entity who = context.Get(_on);
        if (!_acts.TryFindRun(who, out run, out role))
        {
            return false;
        }

        ActFile file = _acts.GetFile(run)!;
        return (_cast.Act.Length == 0 || file.Path == _cast.Act) && (_state == ActStateType.None || _acts.GetState(run) == _state);
    }
}

using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Acts.Rules;

/// <summary>
/// The conditions "canAct": <c>{ "type": "canAct", "act": "Acts/Handover.slact" }</c>, whether the instigator could start it with the
/// target now, saying what is lacking unless the file has a text of its own; and "inAct": <c>{ "type": "inAct", "act": "Acts/Dance.slact", "state": "hold", "on": "target" }</c>, whether somebody is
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
    private readonly bool _saysWhy;

    public ActCondition(ActTable acts, ActCast cast, LocalizedText failureText)
    {
        _acts = acts;
        _cast = cast;
        FailureText = failureText;
        _saysWhy = failureText.IsEmpty;
    }

    public ActCondition(ActTable acts, ActCast cast, RuleSubjectType on, ActStateType state, LocalizedText failureText)
        : this(acts, cast, failureText)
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
            bool can = _acts.CanStart(_cast.Act, context.Instigator, context.Target, _cast.Find(in context), out why);
            if (_saysWhy)
            {
                FailureText = why.GetText();
            }

            return can;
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

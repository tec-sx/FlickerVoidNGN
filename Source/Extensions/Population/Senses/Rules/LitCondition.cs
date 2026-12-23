using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>The condition "lit": the instigator (or the target) stands in at least so much light: <c>{ "type": "lit", "atLeast": 0.3 }</c>.</summary>
public sealed class LitCondition : Condition
{
    private readonly SubjectTable _subjects;

    public RuleSubjectType On;
    public float AtLeast;

    internal LitCondition(SubjectTable subjects)
    {
        _subjects = subjects;
    }

    public override bool Evaluate(in RuleContext context)
    {
        return _subjects.GetLight(context.Get(On)) >= AtLeast;
    }
}

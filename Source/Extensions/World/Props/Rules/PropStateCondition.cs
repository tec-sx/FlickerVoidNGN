using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>Whether a prop is in a state: <c>{ "type": "propState", "is": "broken" }</c>.</summary>
public sealed class PropStateCondition : Condition
{
    public const string Name = "propState";

    private readonly PropTable _props;
    private readonly PropSubject _subject;
    private readonly PropFlags _state;

    internal PropStateCondition(PropTable props, PropSubject subject, PropFlags state)
    {
        _props = props;
        _subject = subject;
        _state = state;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity prop = _subject.Find(in context);
        return !prop.IsNone && (_props.GetFlags(prop) & _state) != 0;
    }
}

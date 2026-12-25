using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>Whether a part of a prop is open or opening: <c>{ "type": "partOpen", "part": "Lid" }</c>, the first that moves when none is named.</summary>
public sealed class PropPartCondition : Condition
{
    public const string Name = "partOpen";

    private readonly PropTable _props;
    private readonly PropSubject _subject;
    private readonly string _part;

    internal PropPartCondition(PropTable props, PropSubject subject, string part)
    {
        _props = props;
        _subject = subject;
        _part = part;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity prop = _subject.Find(in context);
        if (prop.IsNone)
        {
            return false;
        }

        int part = _props.Parts.FindFirst(prop);
        if (_part.Length > 0)
        {
            part = _props.Parts.Find(prop, _part);
        }

        return part >= 0 && _props.Parts.IsOpen(prop, part);
    }
}

using System;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>Whether a prop is made of a matter: <c>{ "type": "propMatter", "is": "Glass" }</c>.</summary>
public sealed class PropMatterCondition : Condition
{
    public const string Name = "propMatter";

    private readonly PropTable _props;
    private readonly PropSubject _subject;
    private readonly string _matter;

    internal PropMatterCondition(PropTable props, PropSubject subject, string matter)
    {
        _props = props;
        _subject = subject;
        _matter = matter;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity prop = _subject.Find(in context);
        if (prop.IsNone)
        {
            return false;
        }

        PropMatter matter = _props.GetMatter(prop);
        return string.Equals(matter.Name, _matter, StringComparison.Ordinal);
    }
}

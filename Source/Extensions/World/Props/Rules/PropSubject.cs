using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>The prop a condition or an effect is about: the <c>entity</c> it names, else the rule's target, or the prop either is a part of.</summary>
internal readonly struct PropSubject
{
    private readonly PropTable _props;
    private readonly EntityNames _names;
    private readonly EntityId _id;

    public PropSubject(PropTable props, EntityNames names, FieldReader fields)
    {
        _props = props;
        _names = names;
        _id = fields.Id("entity"u8);
    }

    /// <summary>None when it is no prop.</summary>
    public Entity Find(in RuleContext context)
    {
        return _props.FindProp(FindEntity(in context));
    }

    /// <summary>What was named itself, which may be a part.</summary>
    public Entity FindEntity(in RuleContext context)
    {
        if (_id.IsNone)
        {
            return context.Target;
        }

        return _names.Find(_id);
    }
}

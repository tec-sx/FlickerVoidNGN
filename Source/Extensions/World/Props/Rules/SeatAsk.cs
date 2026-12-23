using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Rules;

/// <summary>
/// Which seat a rule or a task means: with a <c>radius</c> in metres the nearest free one around who asks, of the props that carry the
/// tag <c>kind</c> when it names one; else the nearest free one of the rule's prop.
/// </summary>
internal readonly struct SeatAsk
{
    private const float MostRadius = 200;

    private readonly PropTable _props;
    private readonly TransformManager _transforms;
    private readonly PropSubject _subject;
    private readonly float _radius;
    private readonly Tag _kind;

    public SeatAsk(PropTable props, TransformManager transforms, PropSubject subject, float radius, Tag kind)
    {
        _props = props;
        _transforms = transforms;
        _subject = subject;
        _radius = radius;
        _kind = kind;
    }

    public static SeatAsk Read(PropTable props, EntityNames names, TransformManager transforms, TagRegistry tags, FieldReader fields)
    {
        PropSubject subject = new PropSubject(props, names, fields);
        float radius = 0;
        Tag kind = Tag.None;
        JsonElement value;
        if (fields.TryGet("radius"u8, out value))
        {
            radius = fields.Number("radius"u8, 10, 0.5f, MostRadius);
        }

        if (fields.TryGet("kind"u8, out value))
        {
            kind = fields.KnownTag("kind"u8, tags);
        }

        return new SeatAsk(props, transforms, subject, radius, kind);
    }

    public bool TryFind(in RuleContext context, out Entity prop, out int seat)
    {
        Entity who = context.Instigator;
        prop = Entity.None;
        seat = -1;
        if (!_transforms.Has(who))
        {
            return false;
        }

        Vector3 near = _transforms.GetWorldPosition(who);
        if (_radius > 0)
        {
            return _props.Seats.TryFindSeat(near, _radius, who, _kind, out prop, out seat);
        }

        prop = _subject.Find(in context);
        if (!prop.IsNone)
        {
            seat = _props.Seats.FindFreeSeat(prop, near, who);
        }

        return seat >= 0;
    }
}

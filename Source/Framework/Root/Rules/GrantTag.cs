using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>The effect "grantTag" (or "revokeTag" when <see cref="Revoke"/>): <c>{ "type": "grantTag", "tag": "Status.Drunk", "on": "instigator" }</c></summary>
public sealed class GrantTag : Effect
{
    public Tag Tag;
    public RuleSubjectType On;
    public bool Revoke;

    public override void Apply(in RuleContext context)
    {
        if (Revoke)
        {
            context.Tags.Revoke(context.Get(On), Tag);
        }
        else
        {
            context.Tags.Grant(context.Get(On), Tag);
        }
    }

    public static GrantTag Read(JsonElement data, TagRegistry tags, bool revoke)
    {
        GrantTag effect = new GrantTag();
        FieldReader fields = FieldReader.ForRule(data);
        effect.Tag = fields.KnownTag("tag"u8, tags);
        if (effect.Tag.IsNone)
        {
            fields.Tell("tag"u8, "is left out.");
        }

        effect.On = fields.Subject(RuleSubjectType.Target);
        effect.Revoke = revoke;
        return effect;
    }
}

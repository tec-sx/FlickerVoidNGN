using System.Text.Json;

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
        effect.Tag = RuleReading.ReadTag(data, "tag", tags);
        effect.On = RuleReading.ReadSubject(data);
        effect.Revoke = revoke;
        return effect;
    }
}

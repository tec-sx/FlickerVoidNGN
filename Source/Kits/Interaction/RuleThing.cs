using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The thing a lock or toggle rule is about: an entity named by its id (<c>"entity": "&lt;id&gt;"</c>, a gate a lever opens), else
/// the target, or the instigator (<c>"on": "instigator"</c>).
/// </summary>
public readonly struct RuleThing
{
    /// <summary>The key of the field naming the entity; an empty one names none.</summary>
    public const string EntityKey = "entity";

    public readonly EntityId Id;
    public readonly RuleSubjectType On;

    public RuleThing(EntityId id, RuleSubjectType on)
    {
        Id = id;
        On = on;
    }

    public Entity Find(in RuleContext context, EntityNames names)
    {
        if (!Id.IsNone)
        {
            return names.Find(Id);
        }

        return context.Get(On);
    }

    public static RuleThing Read(JsonElement data)
    {
        EntityId id = default;
        string? text = KindReading.ReadText(data, "entity"u8);
        if (text is not null && text.Length > 0 && !EntityId.TryParse(text, out id))
        {
            throw new JsonException("The entity '" + text + "' is not an id of sixteen hex digits.");
        }

        RuleSubjectType on = RuleSubjectType.Target;
        if (KindReading.ReadText(data, "on"u8) == "instigator")
        {
            on = RuleSubjectType.Instigator;
        }

        return new RuleThing(id, on);
    }
}

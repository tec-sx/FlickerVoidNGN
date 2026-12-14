using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>Who a condition or an effect is about, and the stores it reads and changes.</summary>
public readonly struct RuleContext
{
    public readonly Entity Instigator;
    public readonly Entity Target;
    public readonly FactDatabase Facts;
    public readonly TagTable Tags;
    public readonly EntityManager Entities;

    public RuleContext(Entity instigator, Entity target, FactDatabase facts, TagTable tags, EntityManager entities)
    {
        Instigator = instigator;
        Target = target;
        Facts = facts;
        Tags = tags;
        Entities = entities;
    }

    /// <summary>The instigator or the target, as a rule names it.</summary>
    public Entity Get(RuleSubjectType subject)
    {
        if (subject == RuleSubjectType.Instigator)
        {
            return Instigator;
        }

        return Target;
    }
}

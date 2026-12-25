using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Abilities;

/// <summary>The kit's effects, on the instigator unless <c>"on": "target"</c>: <c>useAbility</c>, at the other of the two, and with <see cref="Cancels"/> <c>cancelAbility</c>.</summary>
public sealed class AbilityEffect : Effect
{
    public RuleSubjectType On;
    public DefinitionRef<AbilityDefinition> Ability = new DefinitionRef<AbilityDefinition>();
    public bool Cancels;

    private readonly AbilityManager _abilities;

    public AbilityEffect(AbilityManager abilities)
    {
        _abilities = abilities;
    }

    public override void Apply(in RuleContext context)
    {
        AbilityDefinition? ability = Ability.Value;
        if (ability is null)
        {
            return;
        }

        Entity user = context.Get(On);
        if (Cancels)
        {
            _abilities.Cancel(user, ability);
            return;
        }

        Entity target = GetOther(On, in context);
        _abilities.Use(user, ability, target);
    }

    internal static Entity GetOther(RuleSubjectType on, in RuleContext context)
    {
        if (on == RuleSubjectType.Target)
        {
            return context.Instigator;
        }

        return context.Target;
    }
}

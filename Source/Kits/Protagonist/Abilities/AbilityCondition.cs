using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Abilities;

/// <summary>
/// The kit's conditions, about the instigator unless <c>"on": "target"</c>: <c>hasAbility</c> (<c>ability</c>, at least <c>level</c>),
/// and with <see cref="Now"/> <c>canUseAbility</c>, on the other of the two.
/// </summary>
public sealed class AbilityCondition : Condition
{
    public RuleSubjectType On;
    public DefinitionRef<AbilityDefinition> Ability = new DefinitionRef<AbilityDefinition>();
    public int Level;
    public bool Now;

    private readonly AbilityManager _abilities;

    public AbilityCondition(AbilityManager abilities)
    {
        _abilities = abilities;
    }

    public override bool Evaluate(in RuleContext context)
    {
        AbilityDefinition? ability = Ability.Value;
        if (ability is null)
        {
            return false;
        }

        if (FailureText.IsEmpty)
        {
            FailureText = ability.Name;
        }

        Entity user = context.Get(On);
        if (!Now)
        {
            return _abilities.GetLevel(user, ability) >= Level;
        }

        LocalizedText needs;
        Entity target = AbilityEffect.GetOther(On, in context);
        return _abilities.CanUse(user, ability, target, out needs);
    }
}

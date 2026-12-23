using System;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Abilities;

/// <summary>Reads the kit's conditions, effects and task by their names.</summary>
internal sealed class AbilityRuleReader
{
    private readonly AbilityManager _abilities;
    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public AbilityRuleReader(AbilityManager abilities, DefinitionLibrary definitions, TagRegistry tags)
    {
        _abilities = abilities;
        _definitions = definitions;
        _tags = tags;
    }

    public void Register(RuleTypes rules, BehaviourTaskTypes tasks)
    {
        rules.RegisterCondition("hasAbility", ReadHas);
        rules.RegisterCondition("canUseAbility", ReadCanUse);
        rules.RegisterEffect("useAbility", ReadUse);
        rules.RegisterEffect("cancelAbility", ReadCancel);
        tasks.Register(UseAbilityTask.Name, ReadTask);
    }

    private Condition ReadHas(FieldReader fields)
    {
        AbilityCondition condition = MakeCondition(fields);
        condition.Level = fields.Int("level"u8, 1, 1, ModifierDefinition.MostLevels);
        return condition;
    }

    private Condition ReadCanUse(FieldReader fields)
    {
        AbilityCondition condition = MakeCondition(fields);
        condition.Now = true;
        return condition;
    }

    private Effect ReadUse(FieldReader fields)
    {
        return MakeEffect(fields);
    }

    private Effect ReadCancel(FieldReader fields)
    {
        AbilityEffect effect = MakeEffect(fields);
        effect.Cancels = true;
        return effect;
    }

    private BehaviourTask ReadTask(FieldReader fields)
    {
        UseAbilityTask task = new UseAbilityTask(_abilities);
        task.Ability = ReadAbility(fields);
        return task;
    }

    private AbilityCondition MakeCondition(FieldReader fields)
    {
        AbilityCondition condition = new AbilityCondition(_abilities);
        condition.FailureText = fields.Localized("failureText"u8);
        condition.On = fields.Subject(RuleSubjectType.Instigator);
        condition.Ability = ReadAbility(fields);
        return condition;
    }

    private AbilityEffect MakeEffect(FieldReader fields)
    {
        AbilityEffect effect = new AbilityEffect(_abilities);
        effect.On = fields.Subject(RuleSubjectType.Instigator);
        effect.Ability = ReadAbility(fields);
        return effect;
    }

    private DefinitionRef<AbilityDefinition> ReadAbility(FieldReader fields)
    {
        DefinitionRef<AbilityDefinition> reference = fields.Reference<AbilityDefinition>("ability"u8, _definitions, _tags);
        if (reference.IsNone)
        {
            fields.Tell("ability"u8, "is left out.");
        }

        return reference;
    }
}

using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>
/// The kit's effects, on the instigator unless <c>"on": "target"</c>, or on the kept sheet <c>person</c> names wherever the person is:
/// <c>changeAttribute</c> (<c>attribute</c>, <c>add</c>), <c>setAttribute</c> (<c>attribute</c>, <c>value</c>), <c>applyModifier</c>
/// (<c>modifier</c>, <c>source</c>, and <c>level</c> to put it at one rather than one higher), <c>removeModifier</c> (<c>modifier</c>,
/// <c>source</c>, or both) and <c>tellPerson</c> (<c>event</c>); and, by the instigator at the target, <c>rollCheck</c> (<c>check</c>,
/// then the effects <c>passed</c> or <c>failed</c>) and <c>forgetCheck</c> (<c>check</c>).
/// </summary>
public sealed class AttributeEffect : Effect
{
    public AttributeRuleType Type;
    public RuleSubjectType On;
    public Tag Person;
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();
    public DefinitionRef<ModifierDefinition> Modifier = new DefinitionRef<ModifierDefinition>();
    public DefinitionRef<CheckDefinition> Check = new DefinitionRef<CheckDefinition>();

    /// <summary>What is added or set.</summary>
    public float Value;

    /// <summary>The modifier's source, or the person event.</summary>
    public Tag Subject;
    public int Level;
    public EffectList Passed = EffectList.Empty;
    public EffectList Failed = EffectList.Empty;

    private readonly Sheets _sheets;
    private readonly Checks _checks;

    public AttributeEffect(Sheets sheets, Checks checks)
    {
        _sheets = sheets;
        _checks = checks;
    }

    public override void Apply(in RuleContext context)
    {
        if (Type == AttributeRuleType.RollCheck || Type == AttributeRuleType.ForgetCheck)
        {
            ApplyCheck(in context);
            return;
        }

        Sheet? sheet = AttributeRuleReader.FindSheet(_sheets, Person, On, in context);
        if (sheet is null)
        {
            return;
        }

        switch (Type)
        {
            case AttributeRuleType.TellPerson:
                _sheets.Tell(sheet, Subject);
                return;
            case AttributeRuleType.RemoveModifier:
                _sheets.Remove(sheet, Modifier.Value, Subject);
                return;
            case AttributeRuleType.ApplyModifier:
                if (Modifier.Value is not null)
                {
                    _sheets.Apply(sheet, Modifier.Value, Subject, Level);
                }

                return;
        }

        if (Attribute.Value is null)
        {
            return;
        }

        if (Type == AttributeRuleType.ChangeAttribute)
        {
            _sheets.Change(sheet, Attribute.Value, Value);
        }
        else
        {
            _sheets.Set(sheet, Attribute.Value, Value);
        }
    }

    private void ApplyCheck(in RuleContext context)
    {
        if (Check.Value is null)
        {
            return;
        }

        if (Type == AttributeRuleType.ForgetCheck)
        {
            _checks.Forget(Check.Value, in context);
            return;
        }

        CheckResult result = _checks.Roll(Check.Value, in context);
        if (result.Passed)
        {
            Passed.Apply(in context);
        }
        else
        {
            Failed.Apply(in context);
        }
    }
}

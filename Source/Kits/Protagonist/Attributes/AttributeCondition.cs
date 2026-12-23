using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>
/// The kit's conditions, about the instigator unless <c>"on": "target"</c>, or about the kept sheet <c>person</c> names wherever the
/// person is: <c>attribute</c> (<c>attribute</c>, <c>compare</c>, at least when not written, <c>value</c>, and <c>base</c> for the number
/// before any modifier), <c>hasModifier</c> (<c>modifier</c>, at least <c>level</c>) and <c>canTake</c> (<c>modifier</c>); and, about
/// the instigator at the target, <c>check</c> (its number and bonuses alone reach the difficulty) and <c>checkIs</c> (<c>state</c>).
/// With no failure text of its own a condition says the name of what it asks about.
/// </summary>
public sealed class AttributeCondition : Condition
{
    public AttributeRuleType Type;
    public RuleSubjectType On;
    public Tag Person;
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();
    public DefinitionRef<ModifierDefinition> Modifier = new DefinitionRef<ModifierDefinition>();
    public DefinitionRef<CheckDefinition> Check = new DefinitionRef<CheckDefinition>();
    public CompareType Compare;
    public float Value;
    public bool Base;
    public int Level;
    public CheckStateType State;

    private readonly Sheets _sheets;
    private readonly Checks _checks;

    public AttributeCondition(Sheets sheets, Checks checks)
    {
        _sheets = sheets;
        _checks = checks;
    }

    public override bool Evaluate(in RuleContext context)
    {
        if (FailureText.IsEmpty)
        {
            FailureText = FindName();
        }

        if (Type == AttributeRuleType.Check)
        {
            return Check.Value is not null && _checks.Reaches(Check.Value, in context);
        }

        if (Type == AttributeRuleType.CheckIs)
        {
            return Check.Value is not null && _checks.GetState(Check.Value, in context) == State;
        }

        Sheet? sheet = AttributeRuleReader.FindSheet(_sheets, Person, On, in context);
        if (sheet is null)
        {
            return false;
        }

        switch (Type)
        {
            case AttributeRuleType.HasModifier:
                return Modifier.Value is not null && sheet.GetLevel(Modifier.Value) >= Level;
            case AttributeRuleType.CanTake:
                LocalizedText needs;
                return Modifier.Value is not null && _sheets.CanTake(sheet, Modifier.Value, out needs);
        }

        if (Attribute.Value is null)
        {
            return false;
        }

        float have = sheet.Get(Attribute.Value);
        if (Base)
        {
            have = sheet.GetBase(Attribute.Value);
        }

        return Comparison.Holds(Compare, have, Value);
    }

    private LocalizedText FindName()
    {
        if (Attribute.Value is not null)
        {
            return Attribute.Value.Name;
        }

        if (Modifier.Value is not null)
        {
            return Modifier.Value.Name;
        }

        if (Check.Value is not null)
        {
            return Check.Value.Name;
        }

        return LocalizedText.Empty;
    }
}

using System;
using System.Text.Json;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>Reads the kit's conditions and effects by their names.</summary>
internal sealed class AttributeRuleReader
{
    private static readonly string[] StateNames = new string[] { "untried", "failed", "passed" };

    private readonly Sheets _sheets;
    private readonly Checks _checks;
    private readonly RuleTypes _rules;
    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public AttributeRuleReader(Sheets sheets, Checks checks, RuleTypes rules, DefinitionLibrary definitions, TagRegistry tags)
    {
        _sheets = sheets;
        _checks = checks;
        _rules = rules;
        _definitions = definitions;
        _tags = tags;
    }

    public void Register()
    {
        _rules.RegisterCondition("attribute", ReadAttribute);
        _rules.RegisterCondition("hasModifier", ReadHasModifier);
        _rules.RegisterCondition("canTake", ReadCanTake);
        _rules.RegisterCondition("check", ReadCheck);
        _rules.RegisterCondition("checkIs", ReadCheckIs);
        _rules.RegisterEffect("changeAttribute", ReadChange);
        _rules.RegisterEffect("setAttribute", ReadSet);
        _rules.RegisterEffect("applyModifier", ReadApply);
        _rules.RegisterEffect("removeModifier", ReadRemove);
        _rules.RegisterEffect("tellPerson", ReadTell);
        _rules.RegisterEffect("rollCheck", ReadRoll);
        _rules.RegisterEffect("forgetCheck", ReadForget);
    }

    /// <summary>The sheet a rule is about: the person it names, else the instigator's or the target's.</summary>
    public static Sheet? FindSheet(Sheets sheets, Tag person, RuleSubjectType on, in RuleContext context)
    {
        if (!person.IsNone)
        {
            return sheets.Find(person);
        }

        return sheets.Find(context.Get(on));
    }

    private Condition ReadAttribute(FieldReader fields)
    {
        AttributeCondition condition = MakeCondition(fields, AttributeRuleType.Attribute);
        ReadPerson(fields, out condition.On, out condition.Person);
        condition.Attribute = ReadNeeded<AttributeDefinition>(fields, "attribute"u8);
        condition.Compare = fields.Compare(CompareType.GreaterOrEqual);
        condition.Value = fields.Number("value"u8, 0, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        condition.Base = fields.Switch("base"u8, false);
        return condition;
    }

    private Condition ReadHasModifier(FieldReader fields)
    {
        AttributeCondition condition = MakeCondition(fields, AttributeRuleType.HasModifier);
        ReadPerson(fields, out condition.On, out condition.Person);
        condition.Modifier = ReadNeeded<ModifierDefinition>(fields, "modifier"u8);
        condition.Level = fields.Int("level"u8, 1, 1, ModifierDefinition.MostLevels);
        return condition;
    }

    private Condition ReadCanTake(FieldReader fields)
    {
        AttributeCondition condition = MakeCondition(fields, AttributeRuleType.CanTake);
        ReadPerson(fields, out condition.On, out condition.Person);
        condition.Modifier = ReadNeeded<ModifierDefinition>(fields, "modifier"u8);
        return condition;
    }

    private Condition ReadCheck(FieldReader fields)
    {
        AttributeCondition condition = MakeCondition(fields, AttributeRuleType.Check);
        condition.Check = ReadNeeded<CheckDefinition>(fields, "check"u8);
        return condition;
    }

    private Condition ReadCheckIs(FieldReader fields)
    {
        AttributeCondition condition = MakeCondition(fields, AttributeRuleType.CheckIs);
        condition.Check = ReadNeeded<CheckDefinition>(fields, "check"u8);
        condition.State = (CheckStateType)fields.Word("state"u8, StateNames, (int)CheckStateType.Passed);
        return condition;
    }

    private Effect ReadChange(FieldReader fields)
    {
        AttributeEffect effect = MakeEffect(fields, AttributeRuleType.ChangeAttribute);
        effect.Attribute = ReadNeeded<AttributeDefinition>(fields, "attribute"u8);
        effect.Value = fields.Number("add"u8, 0, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        return effect;
    }

    private Effect ReadSet(FieldReader fields)
    {
        AttributeEffect effect = MakeEffect(fields, AttributeRuleType.SetAttribute);
        effect.Attribute = ReadNeeded<AttributeDefinition>(fields, "attribute"u8);
        effect.Value = fields.Number("value"u8, 0, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        return effect;
    }

    private Effect ReadApply(FieldReader fields)
    {
        AttributeEffect effect = MakeEffect(fields, AttributeRuleType.ApplyModifier);
        effect.Modifier = ReadNeeded<ModifierDefinition>(fields, "modifier"u8);
        effect.Subject = fields.KnownTag("source"u8, _tags);
        effect.Level = fields.Int("level"u8, 0, 0, ModifierDefinition.MostLevels);
        return effect;
    }

    private Effect ReadRemove(FieldReader fields)
    {
        AttributeEffect effect = MakeEffect(fields, AttributeRuleType.RemoveModifier);
        effect.Modifier = fields.Reference<ModifierDefinition>("modifier"u8, _definitions, _tags);
        effect.Subject = fields.KnownTag("source"u8, _tags);
        if (effect.Modifier.IsNone && effect.Subject.IsNone)
        {
            fields.TellWhole("names neither a modifier nor a source.");
        }

        return effect;
    }

    private Effect ReadTell(FieldReader fields)
    {
        AttributeEffect effect = MakeEffect(fields, AttributeRuleType.TellPerson);
        effect.Subject = fields.KnownTag("event"u8, _tags);
        if (effect.Subject.IsNone)
        {
            fields.Tell("event"u8, "is left out.");
        }

        return effect;
    }

    private Effect ReadRoll(FieldReader fields)
    {
        AttributeEffect effect = new AttributeEffect(_sheets, _checks);
        effect.Type = AttributeRuleType.RollCheck;
        effect.Check = ReadNeeded<CheckDefinition>(fields, "check"u8);
        effect.Passed = ReadEffects(fields, "passed"u8);
        effect.Failed = ReadEffects(fields, "failed"u8);
        return effect;
    }

    private Effect ReadForget(FieldReader fields)
    {
        AttributeEffect effect = new AttributeEffect(_sheets, _checks);
        effect.Type = AttributeRuleType.ForgetCheck;
        effect.Check = ReadNeeded<CheckDefinition>(fields, "check"u8);
        return effect;
    }

    private AttributeCondition MakeCondition(FieldReader fields, AttributeRuleType type)
    {
        AttributeCondition condition = new AttributeCondition(_sheets, _checks);
        condition.Type = type;
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private AttributeEffect MakeEffect(FieldReader fields, AttributeRuleType type)
    {
        AttributeEffect effect = new AttributeEffect(_sheets, _checks);
        effect.Type = type;
        ReadPerson(fields, out effect.On, out effect.Person);
        return effect;
    }

    private void ReadPerson(FieldReader fields, out RuleSubjectType on, out Tag person)
    {
        on = fields.Subject(RuleSubjectType.Instigator);
        person = fields.KnownTag("person"u8, _tags);
    }

    private DefinitionRef<T> ReadNeeded<T>(FieldReader fields, ReadOnlySpan<byte> name) where T : Definition
    {
        DefinitionRef<T> reference = fields.Reference<T>(name, _definitions, _tags);
        if (reference.IsNone)
        {
            fields.Tell(name, "is left out.");
        }

        return reference;
    }

    // Read as the rule is, so what is wrong in them throws and is told with it.
    private EffectList ReadEffects(FieldReader fields, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (!fields.TryGetList(name, out value))
        {
            return EffectList.Empty;
        }

        return _rules.ReadEffects(value);
    }
}

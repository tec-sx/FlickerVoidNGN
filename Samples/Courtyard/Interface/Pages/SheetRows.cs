using System;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The rows the cards of the SHEET and PERKS pages share, told in words of the player's: what a modifier is, what it would change, and
/// what a condition lacks with everything that could give it.
/// </summary>
internal sealed class SheetRows
{
    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly Checks _checks;
    private readonly Tag _perk;
    private readonly Tag _item;

    public SheetRows(Game game, AttributesKit attributes)
    {
        _game = game;
        _sheets = attributes.Sheets;
        _checks = attributes.Checks;
        _perk = game.Tags.Declare("Perk");
        _item = game.Tags.Declare("Item");
    }

    public static string Number(float value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string Signed(float value)
    {
        return value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
    }

    /// <summary>What a line of a modifier does to its number: +2, x 1.5 or = 3.</summary>
    public static string Amount(ModifierOpType op, float value)
    {
        switch (op)
        {
            case ModifierOpType.Times:
                return "x " + Number(value);
            case ModifierOpType.Set:
                return "= " + Number(value);
            default:
                return Signed(value);
        }
    }

    public string Text(in LocalizedText text)
    {
        return _game.Texts.Get(in text);
    }

    /// <summary>Adds a row by its name's text.</summary>
    public SheetPart Add(SheetBlock block, in LocalizedText name, string value, string note)
    {
        string text = _game.Texts.Get(in name);
        return block.Add(text, value, note);
    }

    /// <summary>The name of an attribute's group in capitals: SKILL for Skill.Persuasion.</summary>
    public string Group(AttributeDefinition attribute)
    {
        Tag group = attribute.Category;
        if (group.IsNone)
        {
            group = _game.Tags.GetParent(attribute.Id);
        }

        if (group.IsNone)
        {
            return string.Empty;
        }

        string name = _game.Tags.GetName(group);
        int dot = name.LastIndexOf('.');
        return name.Substring(dot + 1).ToUpperInvariant();
    }

    public bool IsPerk(ModifierDefinition modifier)
    {
        return _game.Tags.IsA(modifier.Id, _perk);
    }

    /// <summary>What a modifier is to the player: a perk, an item's gift, a state that passes, or the ability that brings that state.</summary>
    public string Kind(ModifierDefinition modifier)
    {
        if (IsPerk(modifier))
        {
            return Text(in CourtyardTexts.Perk);
        }

        if (!modifier.Source.IsNone && _game.Tags.IsA(modifier.Source, _item))
        {
            return Text(in CourtyardTexts.Item);
        }

        ReadOnlySpan<AbilityDefinition> abilities = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < abilities.Length; i++)
        {
            Effect[] effects = abilities[i].Effects.Effects;
            for (int e = 0; e < effects.Length; e++)
            {
                AttributeEffect? effect = effects[e] as AttributeEffect;
                if (effect is not null && effect.Type == AttributeRuleType.ApplyModifier && effect.Modifier.Value == modifier)
                {
                    string by = Text(in CourtyardTexts.By);
                    string ability = Text(in abilities[i].Name);
                    return by + " " + ability.ToUpperInvariant();
                }
            }
        }

        return Text(in CourtyardTexts.State);
    }

    /// <summary>The check's chance now, or with its number that much higher, as a percentage.</summary>
    public string Chance(CheckDefinition check, float more)
    {
        RuleContext context = new RuleContext(_game.Player, Entity.None, _game.Facts, _game.EntityTags, _game.Entities);
        float odds = _checks.GetOdds(check, in context, more);
        return (odds * 100).ToString("0", CultureInfo.InvariantCulture) + " %";
    }

    /// <summary>What the modifier would change on the sheet: each number before and after, under it each check that asks it, and what it grants.</summary>
    public void AddChanges(SheetBlock block, Sheet sheet, ModifierDefinition modifier)
    {
        ReadOnlySpan<AttributeDefinition> attributes = _sheets.Attributes;
        SheetTrial trial = new SheetTrial(sheet, attributes);
        trial.Put(modifier);
        trial.WorkOut();
        for (int i = 0; i < attributes.Length; i++)
        {
            float was = sheet.Get(attributes[i]);
            float value = trial.Get(attributes[i]);
            if (was != value)
            {
                AddChange(block, attributes[i], was, value);
            }
        }

        AddGrants(block, modifier);
    }

    /// <summary>A number before and after, and under it the chances it moves.</summary>
    public void AddChange(SheetBlock block, AttributeDefinition attribute, float was, float value)
    {
        string amount = Number(value);
        SheetPart part = Add(block, in attribute.Name, amount, string.Empty);
        part.Before = Number(was);
        part.Stand = SheetStandType.Own;
        if (value > was == attribute.LessIsBetter)
        {
            part.Stand = SheetStandType.Short;
        }

        string word = Text(in CourtyardTexts.Check);
        ReadOnlySpan<CheckDefinition> checks = _game.Definitions.All<CheckDefinition>();
        for (int i = 0; i < checks.Length; i++)
        {
            if (checks[i].Attribute.Value != attribute || !checks[i].Against.IsNone)
            {
                continue;
            }

            string before = Chance(checks[i], 0);
            string after = Chance(checks[i], value - was);
            if (before != after)
            {
                SheetPart chance = Add(block, in checks[i].Name, after, word);
                chance.Before = before;
                chance.IsUnder = true;
            }
        }
    }

    /// <summary>The abilities a modifier gives.</summary>
    public void AddGrants(SheetBlock block, ModifierDefinition modifier)
    {
        string word = Text(in CourtyardTexts.Ability);
        for (int i = 0; i < modifier.Grants.Length; i++)
        {
            AbilityDefinition? ability;
            if (_game.Definitions.TryGet<AbilityDefinition>(modifier.Grants[i], out ability) && ability is not null)
            {
                Add(block, in ability.Name, string.Empty, word);
            }
        }
    }

    /// <summary>Each condition with how far it is met, and under a number that lacks what could raise it; whether any lacks.</summary>
    public bool AddConditions(SheetBlock block, Sheet sheet, ModifierDefinition perk)
    {
        bool lacks = false;
        RuleContext context = new RuleContext(sheet.Entity, sheet.Entity, _game.Facts, _game.EntityTags, _game.Entities);
        Condition[] conditions = perk.Requires.Conditions.Conditions;
        for (int i = 0; i < conditions.Length; i++)
        {
            bool isMet = conditions[i].Evaluate(in context);
            lacks |= !isMet;
            AttributeCondition? asked = conditions[i] as AttributeCondition;
            if (asked is not null && asked.Type == AttributeRuleType.Attribute && asked.Attribute.Value is not null)
            {
                AttributeDefinition attribute = asked.Attribute.Value;
                string reach = Reach(sheet, asked);
                SheetPart number = Add(block, in attribute.Name, reach, string.Empty);
                number.Stand = isMet ? SheetStandType.Own : SheetStandType.Short;
                if (!isMet && (asked.Compare == CompareType.GreaterOrEqual || asked.Compare == CompareType.Greater))
                {
                    AddRaises(block, sheet, attribute, perk);
                }

                continue;
            }

            LocalizedText state = isMet ? CourtyardTexts.Met : CourtyardTexts.NotYet;
            string word = Text(in state);
            SheetPart part = Add(block, in conditions[i].FailureText, word, string.Empty);
            part.Stand = isMet ? SheetStandType.Own : SheetStandType.Short;
        }

        return lacks;
    }

    /// <summary>The number a condition reads and the one it asks for: 3 / 8.</summary>
    public static string Reach(Sheet sheet, AttributeCondition asked)
    {
        AttributeDefinition attribute = asked.Attribute.Value!;
        float have = sheet.Get(attribute);
        if (asked.Base)
        {
            have = sheet.GetBase(attribute);
        }

        return Number(have) + " / " + Number(asked.Value);
    }

    // What adds to the attribute and does not count on the sheet now.
    private void AddRaises(SheetBlock block, Sheet sheet, AttributeDefinition attribute, ModifierDefinition perk)
    {
        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            ModifierLine[] lines = modifiers[i].Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                bool raises = lines[l].Attribute.Value == attribute && lines[l].Op == ModifierOpType.Add && lines[l].Value > 0;
                if (!raises || modifiers[i] == perk || IsAwake(sheet, modifiers[i]))
                {
                    continue;
                }

                LocalizedText needs;
                string amount = Signed(lines[l].Value);
                string kind = Kind(modifiers[i]);
                SheetPart part = Add(block, in modifiers[i].Name, amount, kind);
                part.IsUnder = true;
                if (IsPerk(modifiers[i]) && _sheets.CanTake(sheet, modifiers[i], out needs))
                {
                    part.Stand = SheetStandType.Open;
                }
            }
        }
    }

    private static bool IsAwake(Sheet sheet, ModifierDefinition modifier)
    {
        ReadOnlySpan<AppliedModifier> on = sheet.Modifiers;
        for (int i = 0; i < on.Length; i++)
        {
            if (on[i].Definition == modifier && on[i].IsAwake)
            {
                return true;
            }
        }

        return false;
    }
}

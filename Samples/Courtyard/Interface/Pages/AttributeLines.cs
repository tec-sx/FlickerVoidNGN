using System;
using System.Collections.Generic;
using Straylight.Framework;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>The player's attributes for the SHEET page, grouped by category, each with where its number comes from and what asks for it.</summary>
public sealed class AttributeLines : SheetSource
{
    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly SheetRows _rows;
    private readonly List<BreakdownLine> _breakdown = new List<BreakdownLine>();

    public AttributeLines(Game game, AttributesKit attributes)
    {
        _game = game;
        _sheets = attributes.Sheets;
        _rows = new SheetRows(game, attributes);
    }

    public override void Fill(SheetContent page)
    {
        Sheet? sheet = _sheets.Find(_game.Player);
        if (sheet is null)
        {
            return;
        }

        string comesFrom = _rows.Text(in CourtyardTexts.ComesFrom);
        string usedFor = _rows.Text(in CourtyardTexts.UsedFor);
        ReadOnlySpan<AttributeDefinition> attributes = _sheets.Attributes;
        for (int i = 0; i < attributes.Length; i++)
        {
            AttributeDefinition attribute = attributes[i];
            float value = sheet.Get(attribute);
            float most = sheet.GetMost(attribute);
            string group = _rows.Group(attribute);
            string name = _rows.Text(in attribute.Name);
            string number = SheetRows.Number(value);
            SheetLine line = page.Add(attribute, group, name, number);
            line.Description = _rows.Text(in attribute.Description);
            if (most > attribute.Least && most < AttributeDefinition.MostNumber)
            {
                line.Share = Math.Clamp((value - attribute.Least) / (most - attribute.Least), 0, 1);
                line.Limit = _rows.Text(in CourtyardTexts.OutOf) + " " + SheetRows.Number(most);
            }

            SheetBlock from = line.AddBlock(comesFrom);
            AddBreakdown(from, sheet, attribute);
            SheetBlock uses = line.AddBlock(usedFor);
            AddUses(uses, sheet, attribute);
        }
    }

    private void AddBreakdown(SheetBlock block, Sheet sheet, AttributeDefinition attribute)
    {
        _breakdown.Clear();
        sheet.Explain(attribute, _breakdown);
        for (int i = 0; i < _breakdown.Count; i++)
        {
            BreakdownLine line = _breakdown[i];
            string amount = SheetRows.Amount(line.Op, line.Value);
            if (i == 0)
            {
                amount = SheetRows.Number(line.Value);
            }

            string word = Note(line.State);
            if (word.Length == 0 && line.Modifier is not null)
            {
                word = _rows.Kind(line.Modifier);
            }

            SheetPart part = _rows.Add(block, in line.Name, amount, word);
            if (line.State != BreakdownStateType.Counted)
            {
                part.Stand = SheetStandType.Shut;
            }
        }
    }

    // The numbers worked out from it, the checks that roll with it, the abilities that cost it, and the perks and the offers of people
    // and things that ask for it.
    private void AddUses(SheetBlock block, Sheet sheet, AttributeDefinition attribute)
    {
        ReadOnlySpan<AttributeDefinition> attributes = _sheets.Attributes;
        for (int i = 0; i < attributes.Length; i++)
        {
            AttributeTerm[] terms = attributes[i].From;
            for (int t = 0; t < terms.Length; t++)
            {
                if (terms[t].Attribute.Value == attribute)
                {
                    string part = SheetRows.Signed(terms[t].Times * sheet.Get(attribute));
                    string group = _rows.Group(attributes[i]);
                    _rows.Add(block, in attributes[i].Name, part, group);
                }
            }
        }

        string check = _rows.Text(in CourtyardTexts.Check);
        ReadOnlySpan<CheckDefinition> checks = _game.Definitions.All<CheckDefinition>();
        for (int i = 0; i < checks.Length; i++)
        {
            if (checks[i].Attribute.Value == attribute)
            {
                string chance = string.Empty;
                if (checks[i].Against.IsNone)
                {
                    chance = _rows.Chance(checks[i], 0);
                }

                _rows.Add(block, in checks[i].Name, chance, check);
            }
        }

        string word = _rows.Text(in CourtyardTexts.Ability);
        ReadOnlySpan<AbilityDefinition> abilities = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < abilities.Length; i++)
        {
            for (int c = 0; c < abilities[i].Costs.Length; c++)
            {
                if (abilities[i].Costs[c].Attribute.Value == attribute)
                {
                    string cost = SheetRows.Signed(abilities[i].Costs[c].Value);
                    _rows.Add(block, in abilities[i].Name, cost, word);
                }
            }

            AddAskers(block, sheet, attribute, abilities[i].Requires, in abilities[i].Name, word);
        }

        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            string kind = _rows.Kind(modifiers[i]);
            AddAskers(block, sheet, attribute, modifiers[i].Requires, in modifiers[i].Name, kind);
        }

        ReadOnlySpan<InteractableDefinition> things = _game.Definitions.All<InteractableDefinition>();
        for (int i = 0; i < things.Length; i++)
        {
            string thing = _rows.Text(in things[i].Name);
            thing = thing.ToUpperInvariant();
            for (int o = 0; o < things[i].Offers.Length; o++)
            {
                AddAskers(block, sheet, attribute, things[i].Offers[o], in things[i].Offers[o].Display, thing);
            }
        }

        if (block.Parts.Count == 0)
        {
            SheetPart none = _rows.Add(block, in CourtyardTexts.UsedForNothing, string.Empty, string.Empty);
            none.Stand = SheetStandType.Shut;
        }
    }

    private void AddAskers(SheetBlock block, Sheet sheet, AttributeDefinition attribute, Requirement requires, in LocalizedText name, string word)
    {
        CheckDefinition? rolled;
        if (_game.Definitions.TryGet(requires.Check, out rolled) && rolled!.Attribute.Value == attribute)
        {
            string chance = string.Empty;
            if (rolled.Against.IsNone)
            {
                chance = _rows.Chance(rolled, 0);
            }

            _rows.Add(block, in name, chance, word);
        }

        Condition[] conditions = requires.Conditions.Conditions;
        for (int i = 0; i < conditions.Length; i++)
        {
            AttributeCondition? asked = conditions[i] as AttributeCondition;
            if (asked is not null && asked.Type == AttributeRuleType.Attribute && asked.Attribute.Value == attribute)
            {
                string reach = SheetRows.Reach(sheet, asked);
                _rows.Add(block, in name, reach, word);
            }
        }
    }

    private string Note(BreakdownStateType state)
    {
        switch (state)
        {
            case BreakdownStateType.Asleep:
                return _rows.Text(in CourtyardTexts.Asleep);
            case BreakdownStateType.Outdone:
                return _rows.Text(in CourtyardTexts.Outdone);
            case BreakdownStateType.Overridden:
                return _rows.Text(in CourtyardTexts.Overridden);
            default:
                return string.Empty;
        }
    }
}

using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The perks (the modifiers named under <c>Perk</c>) and the abilities for the PERKS page: which the player has, which can be learned
/// now with a button that does, what each would change, and what the others lack with everything that could give it.
/// </summary>
public sealed class PerkLines : SheetSource
{
    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly AbilityManager _abilities;
    private readonly SheetRows _rows;

    public PerkLines(Game game, AttributesKit attributes, AbilityManager abilities)
    {
        _game = game;
        _sheets = attributes.Sheets;
        _abilities = abilities;
        _rows = new SheetRows(game, attributes);
    }

    public override void Fill(SheetContent page)
    {
        Sheet? sheet = _sheets.Find(_game.Player);
        if (sheet is null)
        {
            return;
        }

        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (_rows.IsPerk(modifiers[i]))
            {
                AddPerk(page, sheet, modifiers[i]);
            }
        }

        ReadOnlySpan<AbilityDefinition> abilities = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < abilities.Length; i++)
        {
            AddAbility(page, sheet, abilities[i]);
        }
    }

    public override void Act(SheetLine line)
    {
        Sheet? sheet = _sheets.Find(_game.Player);
        ModifierDefinition? perk = line.Subject as ModifierDefinition;
        if (sheet is not null && perk is not null)
        {
            _sheets.Take(sheet, perk);
        }
    }

    private void AddPerk(SheetContent page, Sheet sheet, ModifierDefinition perk)
    {
        LocalizedText needs;
        LocalizedText word;
        SheetStandType stand = Judge(sheet, perk, out word, out needs);
        string group = _rows.Text(in CourtyardTexts.Perks);
        string name = _rows.Text(in perk.Name);
        string value = _rows.Text(in word);
        SheetLine line = page.Add(perk, group, name, value);
        line.Stand = stand;
        line.Description = _rows.Text(in perk.Description);
        if (stand == SheetStandType.Own)
        {
            SheetBlock gives = AddBlock(line, in CourtyardTexts.Gives);
            AddGifts(gives, perk);
            return;
        }

        SheetBlock changes = AddBlock(line, in CourtyardTexts.Changes);
        _rows.AddChanges(changes, sheet, perk);
        bool lacks = false;
        if (perk.Requires.Conditions.Conditions.Length > 0)
        {
            SheetBlock way = AddBlock(line, in CourtyardTexts.WayTo);
            lacks = _rows.AddConditions(way, sheet, perk);
        }

        if (stand == SheetStandType.Open)
        {
            line.Action = _rows.Text(in CourtyardTexts.Learn);
        }
        else if (!lacks)
        {
            line.Reason = _rows.Text(in CourtyardTexts.Needs) + " " + _rows.Text(in needs);
        }
    }

    private SheetBlock AddBlock(SheetLine line, in LocalizedText heading)
    {
        string text = _rows.Text(in heading);
        return line.AddBlock(text);
    }

    private SheetStandType Judge(Sheet sheet, ModifierDefinition perk, out LocalizedText word, out LocalizedText needs)
    {
        bool canTake = _sheets.CanTake(sheet, perk, out needs);
        if (sheet.GetLevel(perk) > 0)
        {
            word = CourtyardTexts.Known;
            return SheetStandType.Own;
        }

        if (canTake)
        {
            word = CourtyardTexts.CanLearn;
            return SheetStandType.Open;
        }

        word = CourtyardTexts.NotYet;
        return SheetStandType.Shut;
    }

    private void AddGifts(SheetBlock block, ModifierDefinition perk)
    {
        for (int i = 0; i < perk.Lines.Length; i++)
        {
            AttributeDefinition? attribute = perk.Lines[i].Attribute.Value;
            if (attribute is not null)
            {
                string amount = SheetRows.Amount(perk.Lines[i].Op, perk.Lines[i].Value);
                string group = _rows.Group(attribute);
                _rows.Add(block, in attribute.Name, amount, group);
            }
        }

        _rows.AddGrants(block, perk);
    }

    private void AddAbility(SheetContent page, Sheet sheet, AbilityDefinition ability)
    {
        Entity player = _game.Player;
        LocalizedText needs = LocalizedText.Empty;
        SheetStandType stand = SheetStandType.Shut;
        LocalizedText word = CourtyardTexts.NotKnown;
        int level = _abilities.GetLevel(player, ability);
        if (level > 0)
        {
            bool canUse = _abilities.CanUse(player, ability, _abilities.PlayerTarget, out needs);
            stand = canUse ? SheetStandType.Own : SheetStandType.Shut;
            word = canUse ? CourtyardTexts.Ready : CourtyardTexts.NotNow;
        }

        string group = _rows.Text(in CourtyardTexts.Abilities);
        string name = _rows.Text(in ability.Name);
        string value = _rows.Text(in word);
        SheetLine line = page.Add(ability, group, name, value);
        line.Stand = stand;
        line.Description = _rows.Text(in ability.Description);
        if (!needs.IsEmpty)
        {
            line.Reason = _rows.Text(in CourtyardTexts.Needs) + " " + _rows.Text(in needs);
        }

        SheetBlock changes = AddBlock(line, in CourtyardTexts.Changes);
        int used = Math.Max(1, level);
        AddUse(changes, sheet, ability, used);
        SheetBlock from = AddBlock(line, in CourtyardTexts.ComesFrom);
        AddGivers(from, sheet, ability);
    }

    // What a use costs and what it puts on its user.
    private void AddUse(SheetBlock block, Sheet sheet, AbilityDefinition ability, int level)
    {
        for (int i = 0; i < ability.Costs.Length; i++)
        {
            AttributeDefinition? attribute = ability.Costs[i].Attribute.Value;
            if (attribute is not null)
            {
                float was = sheet.Get(attribute);
                float left = was + ability.Costs[i].GetValue(level);
                _rows.AddChange(block, attribute, was, left);
            }
        }

        Effect[] effects = ability.Effects.Effects;
        for (int i = 0; i < effects.Length; i++)
        {
            AttributeEffect? effect = effects[i] as AttributeEffect;
            if (effect is null || effect.Type != AttributeRuleType.ApplyModifier || effect.On != RuleSubjectType.Instigator || effect.Modifier.Value is null)
            {
                continue;
            }

            ModifierDefinition modifier = effect.Modifier.Value;
            _rows.AddChanges(block, sheet, modifier);
            if (modifier.Hours > 0)
            {
                string hours = SheetRows.Number(modifier.Hours) + " " + _rows.Text(in CourtyardTexts.Hours);
                _rows.Add(block, in CourtyardTexts.Lasts, hours, string.Empty);
            }
        }

        if (block.Parts.Count == 0)
        {
            SheetPart none = _rows.Add(block, in CourtyardTexts.ChangesNothing, string.Empty, string.Empty);
            none.Stand = SheetStandType.Shut;
        }
    }

    private void AddGivers(SheetBlock block, Sheet sheet, AbilityDefinition ability)
    {
        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (Array.IndexOf(modifiers[i].Grants, ability.Id) < 0)
            {
                continue;
            }

            LocalizedText word;
            LocalizedText needs;
            SheetStandType stand = Judge(sheet, modifiers[i], out word, out needs);
            string state = _rows.Text(in word);
            string kind = _rows.Kind(modifiers[i]);
            SheetPart part = _rows.Add(block, in modifiers[i].Name, state, kind);
            part.Stand = stand;
        }
    }
}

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
        SheetLine line = page.Add(perk, _rows.Text(in CourtyardTexts.Perks), _rows.Text(in perk.Name), _rows.Text(in word));
        line.Stand = stand;
        line.Description = _rows.Text(in perk.Description);
        if (stand == SheetStandType.Own)
        {
            SheetBlock gives = line.AddBlock(_rows.Text(in CourtyardTexts.Gives));
            AddGifts(gives, perk);
            return;
        }

        SheetBlock changes = line.AddBlock(_rows.Text(in CourtyardTexts.Changes));
        _rows.AddChanges(changes, sheet, perk);
        bool lacks = false;
        if (perk.Requires.Conditions.Conditions.Length > 0)
        {
            SheetBlock way = line.AddBlock(_rows.Text(in CourtyardTexts.WayTo));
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
                block.Add(_rows.Text(in attribute.Name), amount, _rows.Group(attribute));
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

        SheetLine line = page.Add(ability, _rows.Text(in CourtyardTexts.Abilities), _rows.Text(in ability.Name), _rows.Text(in word));
        line.Stand = stand;
        line.Description = _rows.Text(in ability.Description);
        if (!needs.IsEmpty)
        {
            line.Reason = _rows.Text(in CourtyardTexts.Needs) + " " + _rows.Text(in needs);
        }

        SheetBlock changes = line.AddBlock(_rows.Text(in CourtyardTexts.Changes));
        AddUse(changes, sheet, ability, Math.Max(1, level));
        SheetBlock from = line.AddBlock(_rows.Text(in CourtyardTexts.ComesFrom));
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
                _rows.AddChange(block, attribute, was, was + ability.Costs[i].GetValue(level));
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
                block.Add(_rows.Text(in CourtyardTexts.Lasts), hours, string.Empty);
            }
        }

        if (block.Parts.Count == 0)
        {
            SheetPart none = block.Add(_rows.Text(in CourtyardTexts.ChangesNothing), string.Empty, string.Empty);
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
            SheetPart part = block.Add(_rows.Text(in modifiers[i].Name), _rows.Text(in word), _rows.Kind(modifiers[i]));
            part.Stand = stand;
        }
    }
}

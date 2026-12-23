using System;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The perks (the modifiers named under <c>Perk</c>) and the abilities for the PERKS page: which the player has, which can be learned
/// now with a button that does, and why the others can't.
/// </summary>
public sealed class PerkLines : SheetSource
{
    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly AbilityManager _abilities;
    private readonly Tag _perk;

    public PerkLines(Game game, Sheets sheets, AbilityManager abilities)
    {
        _game = game;
        _sheets = sheets;
        _abilities = abilities;
        _perk = game.Tags.Declare("Perk");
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
            if (_game.Tags.IsA(modifiers[i].Id, _perk))
            {
                AddPerk(page, sheet, modifiers[i]);
            }
        }

        ReadOnlySpan<AbilityDefinition> abilities = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < abilities.Length; i++)
        {
            AddAbility(page, abilities[i]);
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
        bool canTake = _sheets.CanTake(sheet, perk, out needs);
        SheetStandType stand = SheetStandType.Shut;
        LocalizedText word = CourtyardTexts.NotYet;
        if (sheet.GetLevel(perk) > 0)
        {
            stand = SheetStandType.Own;
            word = CourtyardTexts.Known;
        }
        else if (canTake)
        {
            stand = SheetStandType.Open;
            word = CourtyardTexts.CanLearn;
        }

        SheetLine line = page.Add(perk, _game.Texts.Get(in CourtyardTexts.Perks), _game.Texts.Get(in perk.Name), _game.Texts.Get(in word));
        line.Stand = stand;
        line.Description = _game.Texts.Get(in perk.Description);
        if (canTake)
        {
            line.Action = _game.Texts.Get(in CourtyardTexts.Learn);
        }
        else if (stand == SheetStandType.Shut)
        {
            line.Reason = _game.Texts.Get(in CourtyardTexts.Needs) + " " + _game.Texts.Get(in needs);
        }

        for (int i = 0; i < perk.Lines.Length; i++)
        {
            AttributeDefinition? attribute = perk.Lines[i].Attribute.Value;
            if (attribute is not null)
            {
                string amount = perk.Lines[i].Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                if (perk.Lines[i].Op == ModifierOpType.Times)
                {
                    amount = "x " + perk.Lines[i].Value.ToString("0.##", CultureInfo.InvariantCulture);
                }

                line.Parts.Add(new SheetPart(_game.Texts.Get(in attribute.Name), amount, string.Empty));
            }
        }

        for (int i = 0; i < perk.Grants.Length; i++)
        {
            AbilityDefinition? ability;
            if (_game.Definitions.TryGet<AbilityDefinition>(perk.Grants[i], out ability) && ability is not null)
            {
                line.Parts.Add(new SheetPart(_game.Texts.Get(in ability.Name), _game.Texts.Get(in CourtyardTexts.Gives), string.Empty));
            }
        }
    }

    private void AddAbility(SheetContent page, AbilityDefinition ability)
    {
        Entity player = _game.Player;
        LocalizedText needs = LocalizedText.Empty;
        SheetStandType stand = SheetStandType.Shut;
        LocalizedText word = CourtyardTexts.NotKnown;
        if (_abilities.GetLevel(player, ability) > 0)
        {
            bool canUse = _abilities.CanUse(player, ability, _abilities.PlayerTarget, out needs);
            stand = canUse ? SheetStandType.Own : SheetStandType.Plain;
            word = canUse ? CourtyardTexts.Ready : CourtyardTexts.NotNow;
        }

        SheetLine line = page.Add(ability, _game.Texts.Get(in CourtyardTexts.Abilities), _game.Texts.Get(in ability.Name), _game.Texts.Get(in word));
        line.Stand = stand;
        line.Description = _game.Texts.Get(in ability.Description);
        if (!needs.IsEmpty)
        {
            line.Reason = _game.Texts.Get(in CourtyardTexts.Needs) + " " + _game.Texts.Get(in needs);
        }

        for (int i = 0; i < ability.Costs.Length; i++)
        {
            AttributeDefinition? attribute = ability.Costs[i].Attribute.Value;
            if (attribute is not null)
            {
                string amount = ability.Costs[i].Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
                line.Parts.Add(new SheetPart(_game.Texts.Get(in attribute.Name), amount, string.Empty));
            }
        }
    }
}

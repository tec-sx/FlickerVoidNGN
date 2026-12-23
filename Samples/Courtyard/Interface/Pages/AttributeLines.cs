using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>The player's attributes for the SHEET page, grouped by category, each with what makes up its number.</summary>
public sealed class AttributeLines : SheetSource
{
    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly List<BreakdownLine> _breakdown = new List<BreakdownLine>();

    public AttributeLines(Game game, Sheets sheets)
    {
        _game = game;
        _sheets = sheets;
    }

    public override void Fill(SheetContent page)
    {
        Sheet? sheet = _sheets.Find(_game.Player);
        if (sheet is null)
        {
            return;
        }

        ReadOnlySpan<AttributeDefinition> attributes = _sheets.Attributes;
        for (int i = 0; i < attributes.Length; i++)
        {
            AttributeDefinition attribute = attributes[i];
            float value = sheet.Get(attribute);
            float most = sheet.GetMost(attribute);
            Tag group = attribute.Category;
            if (group.IsNone)
            {
                group = _game.Tags.GetParent(attribute.Id);
            }

            string name = _game.Texts.Get(in attribute.Name);
            SheetLine line = page.Add(attribute, SheetWords.LastName(_game.Tags, group), name, Number(value));
            line.Description = _game.Texts.Get(in attribute.Description);
            if (most > attribute.Least && most < 1e6f)
            {
                line.Share = Math.Clamp((value - attribute.Least) / (most - attribute.Least), 0, 1);
            }

            _breakdown.Clear();
            sheet.Explain(attribute, _breakdown);
            for (int b = 0; b < _breakdown.Count; b++)
            {
                BreakdownLine part = _breakdown[b];
                string amount = Amount(in part);
                if (b == 0)
                {
                    amount = Number(part.Value);
                }

                line.Parts.Add(new SheetPart(_game.Texts.Get(in part.Name), amount, Note(part.State)));
            }
        }
    }

    private string Note(BreakdownStateType state)
    {
        switch (state)
        {
            case BreakdownStateType.Asleep:
                return _game.Texts.Get(in CourtyardTexts.Asleep);
            case BreakdownStateType.Outdone:
                return _game.Texts.Get(in CourtyardTexts.Outdone);
            case BreakdownStateType.Overridden:
                return _game.Texts.Get(in CourtyardTexts.Overridden);
            default:
                return string.Empty;
        }
    }

    private static string Amount(in BreakdownLine part)
    {
        if (part.Op == ModifierOpType.Times)
        {
            return "x " + part.Value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        if (part.Op == ModifierOpType.Set)
        {
            return "= " + Number(part.Value);
        }

        return part.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
    }

    private static string Number(float value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}

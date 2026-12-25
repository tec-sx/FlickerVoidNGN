using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// A person's numbers beside the game's own, for trying what would change them: a sheet as a new game starts it, with every condition
/// taken as met, for the editor, or a person's sheet as it is now, for a page that shows what a perk would do.
/// </summary>
public sealed class SheetTrial
{
    /// <summary>The kind of definition a trial is made of.</summary>
    public const string Kind = "sheet";

    private const int EveryLine = -1;

    private readonly AttributeDefinition[] _attributes;
    private readonly Sheet _sheet;

    /// <summary>The sheet of the definition, without the modifier of the id if it starts with it.</summary>
    public SheetTrial(DefinitionLibrary library, SheetDefinition definition, Tag without)
    {
        ReadOnlySpan<AttributeDefinition> attributes = library.All<AttributeDefinition>();
        _attributes = new AttributeDefinition[attributes.Length];
        _sheet = new Sheet(definition, attributes.Length);
        for (int i = 0; i < attributes.Length; i++)
        {
            int slot = attributes[i].Slot;
            _attributes[slot] = attributes[i];
            _sheet.Bases[slot] = Sheets.GetStart(definition, attributes[i]);
        }

        ReadOnlySpan<ModifierDefinition> modifiers = library.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (definition.Kept && modifiers[i].Standing && modifiers[i].Id != without)
            {
                Put(modifiers[i]);
            }
        }

        for (int i = 0; i < definition.Modifiers.Length; i++)
        {
            ModifierDefinition? modifier = definition.Modifiers[i].Value;
            if (modifier is not null && modifier.Id != without && !(definition.Kept && modifier.Standing))
            {
                Put(modifier);
            }
        }

        WorkOut();
    }

    /// <summary>The person's sheet as it is now.</summary>
    /// <param name="attributes">Every attribute, each after those it is worked out from (<see cref="Sheets.Attributes"/>).</param>
    public SheetTrial(Sheet sheet, ReadOnlySpan<AttributeDefinition> attributes)
    {
        _attributes = attributes.ToArray();
        _sheet = new Sheet(sheet.Definition, attributes.Length);
        sheet.Bases.CopyTo(_sheet.Bases, 0);
        sheet.Values.CopyTo(_sheet.Values, 0);
        _sheet.Items = (AppliedModifier[])sheet.Items.Clone();
        _sheet.Count = sheet.Count;
    }

    public float Get(AttributeDefinition attribute)
    {
        return _sheet.Get(attribute);
    }

    /// <summary>Puts the modifier on the sheet, or a level more of it.</summary>
    public void Put(ModifierDefinition modifier)
    {
        int at = _sheet.Find(modifier, Tag.None);
        if (at >= 0)
        {
            _sheet.Items[at].Level = Math.Min(_sheet.Items[at].Level + 1, modifier.Levels);
            return;
        }

        if (_sheet.Count == _sheet.Items.Length)
        {
            Array.Resize(ref _sheet.Items, _sheet.Count * 2);
        }

        AppliedModifier item = default;
        item.Definition = modifier;
        item.Level = 1;
        item.IsAwake = true;
        item.AwakeLines = EveryLine;
        _sheet.Items[_sheet.Count] = item;
        _sheet.Count++;
    }

    /// <summary>Works every number out again from what is on the sheet.</summary>
    public void WorkOut()
    {
        for (int i = 0; i < _attributes.Length; i++)
        {
            _sheet.Values[i] = SheetMath.WorkOut(_sheet, _attributes[i], null);
        }
    }

    /// <summary>Adds a line for each number that is another than on the sheet before.</summary>
    public void Compare(SheetTrial before, List<PreviewLine> into)
    {
        for (int i = 0; i < _attributes.Length; i++)
        {
            float was = before._sheet.Values[i];
            float value = _sheet.Values[i];
            if (was != value)
            {
                PreviewLine line = MakeLine(_attributes[i], was, value);
                into.Add(line);
            }
        }
    }

    /// <summary>The attribute's change as a line, with its range on this sheet.</summary>
    public PreviewLine MakeLine(AttributeDefinition attribute, float before, float after)
    {
        PreviewLine line = new PreviewLine(attribute.Name.Text, before, after)
        {
            Least = attribute.Least,
            Most = _sheet.GetMost(attribute),
            LessIsBetter = attribute.LessIsBetter,
        };
        return line;
    }
}

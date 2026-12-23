using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Modifiers;

/// <summary>
/// What changes a person's numbers for a while (<c>"type": "modifier"</c>), the one carrier for a status, a perk, a worn thing's gift, a
/// habit's stage and a mark the story left: lines, tags its person carries, and ids it grants (an ability). It sleeps while its
/// conditions (<c>while</c>, about the person) fail. Applied again by the same source it starts its end again and gains a level, up to
/// <c>levels</c>. It lasts until taken away, or until what ends it first: a person event, a count of uses in checks, hours of the
/// world's clock. Nothing ends it by real time.
/// </summary>
public sealed class ModifierDefinition : Definition
{
    public const int MostLines = 16;
    public const int MostLevels = 16;
    public const int MostUses = 999;
    public const float MostHours = 8760;

    /// <summary>What list of the interface shows it.</summary>
    public Tag Category;

    public ModifierLine[] Lines = Array.Empty<ModifierLine>();
    public Tag[] Tags = Array.Empty<Tag>();
    public Tag[] Grants = Array.Empty<Tag>();
    public ConditionSet While = ConditionSet.Empty;

    /// <summary>Of the modifiers of one group only the greatest gain and the greatest loss on each attribute count.</summary>
    public Tag Group;

    [EditRange(1, MostLevels)]
    public int Levels = 1;

    /// <summary>The person event, or a branch of them, that ends it (<c>Person.Rested</c>).</summary>
    public Tag EndsOn;

    /// <summary>It ends once this many checks counted it; 0 for no end.</summary>
    [EditRange(0, MostUses)]
    public int Uses;

    /// <summary>It ends after these hours of the world's clock; 0 for no end.</summary>
    [EditRange(0, MostHours)]
    public float Hours;

    /// <summary>On every kept sheet for the whole game, usually asleep behind its conditions, such as a coat's gift while it is worn.</summary>
    public bool Standing;

    /// <summary>What a standing one comes from (<c>Item.GoodCoat</c>), so the item's card finds it.</summary>
    public Tag Source;

    /// <summary>What a person needs to choose it, as a perk (<see cref="Sheets.Take"/>).</summary>
    public Requirement Requires = new Requirement();

    /// <summary>Whether it or a line of it can sleep.</summary>
    internal bool Sleeps;

    public override void OnLoaded(DefinitionLibrary library)
    {
        Ranges.Cut(library, this, "levels", ref Levels, 1, MostLevels);
        Ranges.Cut(library, this, "uses", ref Uses, 0, MostUses);
        Ranges.Cut(library, this, "hours", ref Hours, 0, MostHours);
        if (Lines.Length > MostLines)
        {
            library.Tell(this, "it has more than " + MostLines + " lines; the rest are left out.");
            Array.Resize(ref Lines, MostLines);
        }

        if (Lines.Length + Tags.Length + Grants.Length == 0)
        {
            library.Tell(this, "it has no line, no tag and nothing it grants, so it does nothing.");
        }

        Sleeps = While.Conditions.Length > 0;
        for (int i = 0; i < Lines.Length; i++)
        {
            ModifierLine line = Lines[i];
            if (line.Attribute.IsNone)
            {
                library.Tell(this, "a line of it names no attribute, so the line does nothing.");
            }

            Ranges.Cut(library, this, "value", ref line.Value, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
            Ranges.Cut(library, this, "perLevel", ref line.PerLevel, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
            Sleeps |= line.While.Conditions.Length > 0;
        }
    }

    public override string GetStandInKind()
    {
        return SheetTrial.Kind;
    }

    /// <summary>The person's numbers without it and with its first level.</summary>
    public override void Preview(DefinitionLibrary library, Definition standIn, List<PreviewLine> into)
    {
        SheetDefinition person = (SheetDefinition)standIn;
        for (int i = 0; i < Lines.Length; i++)
        {
            library.Find(Lines[i].Attribute);
        }

        SheetTrial before = new SheetTrial(library, person, Id);
        SheetTrial after = new SheetTrial(library, person, Id);
        after.Put(this);
        after.WorkOut();
        after.Compare(before, into);
    }
}

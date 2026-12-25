using System;
using System.Collections.Generic;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// One person's numbers: the base of every attribute, changed for good, its value now, worked out from the base and the modifiers on
/// the sheet, and those modifiers in the order they came. It only answers; <see cref="Sheets"/> changes it.
/// </summary>
public sealed class Sheet
{
    /// <summary>The most modifiers on one sheet.</summary>
    public const int MostModifiers = 64;

    internal readonly float[] Starts;
    internal readonly float[] Bases;
    internal readonly float[] Values;
    internal AppliedModifier[] Items = new AppliedModifier[4];
    internal int Count;

    /// <summary>Whether a modifier on it can sleep, so its conditions are asked again as the game changes.</summary>
    internal bool Sleeps;

    /// <summary>Whether it was told that its modifiers wake and sleep each other without end.</summary>
    internal bool IsRestless;

    internal Sheet(SheetDefinition? definition, int attributes)
    {
        Definition = definition;
        Starts = new float[attributes];
        Bases = new float[attributes];
        Values = new float[attributes];
    }

    /// <summary>What it started from; null for one that started from the attributes alone.</summary>
    public SheetDefinition? Definition { get; }

    /// <summary>Its person in a loaded scene; none while there is none, as for a protagonist who is elsewhere.</summary>
    public Entity Entity { get; internal set; }

    /// <summary>Whether it is one person's for the whole game, whatever scene is loaded.</summary>
    public bool IsKept
    {
        get
        {
            return Definition is not null && Definition.Kept;
        }
    }

    /// <summary>The modifiers on it, awake or not, in the order they came.</summary>
    public ReadOnlySpan<AppliedModifier> Modifiers
    {
        get
        {
            return new ReadOnlySpan<AppliedModifier>(Items, 0, Count);
        }
    }

    /// <summary>The attribute's value now.</summary>
    public float Get(AttributeDefinition attribute)
    {
        return Values[attribute.Slot];
    }

    /// <summary>The attribute before any modifier.</summary>
    public float GetBase(AttributeDefinition attribute)
    {
        return Bases[attribute.Slot];
    }

    /// <summary>The most the attribute goes to now, its own or another attribute's value.</summary>
    public float GetMost(AttributeDefinition attribute)
    {
        AttributeDefinition? from = attribute.MostFrom.Value;
        if (from is null)
        {
            return attribute.Most;
        }

        return MathF.Max(attribute.Least, Values[from.Slot]);
    }

    /// <summary>
    /// Every reason the attribute is what it is, added to the list: its base, each line of the modifiers on the sheet with whether it
    /// counts, and its limits. The counted lines give the value.
    /// </summary>
    public void Explain(AttributeDefinition attribute, List<BreakdownLine> into)
    {
        SheetMath.WorkOut(this, attribute, into);
    }

    /// <summary>Whether all of the amount can be added, or taken when below 0: of the base and of the value now, neither leaving the range.</summary>
    public bool CanChange(AttributeDefinition attribute, float amount)
    {
        if (attribute.IsDerived)
        {
            return false;
        }

        float low = MathF.Min(GetBase(attribute), Get(attribute)) + amount;
        float high = MathF.Max(GetBase(attribute), Get(attribute)) + amount;
        return (amount >= 0 || low >= attribute.Least) && (amount <= 0 || high <= GetMost(attribute));
    }

    /// <summary>The highest level the modifier is on at, awake or not, whatever gave it; 0 when it is not on.</summary>
    public int GetLevel(ModifierDefinition modifier)
    {
        int at = FindHighest(modifier);
        if (at < 0)
        {
            return 0;
        }

        return Items[at].Level;
    }

    /// <summary>The highest level of the awake modifiers that grant the id, such as an ability's; 0 when none does.</summary>
    public int GetGrant(Tag id)
    {
        int level = 0;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].IsAwake && Items[i].Level > level && Array.IndexOf(Items[i].Definition.Grants, id) >= 0)
            {
                level = Items[i].Level;
            }
        }

        return level;
    }

    /// <summary>Where the modifier is on at its highest level, whatever gave it; -1 when it is not on.</summary>
    internal int FindHighest(ModifierDefinition modifier)
    {
        int highest = -1;
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Definition == modifier && (highest < 0 || Items[i].Level > Items[highest].Level))
            {
                highest = i;
            }
        }

        return highest;
    }

    internal int Find(ModifierDefinition modifier, Tag source)
    {
        for (int i = 0; i < Count; i++)
        {
            if (Items[i].Definition == modifier && Items[i].Source == source)
            {
                return i;
            }
        }

        return -1;
    }
}

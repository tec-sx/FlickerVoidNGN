using Straylight.Framework.Elements.Models;

namespace Straylight.Kits.Interface.Pages;

/// <summary>A row of a block of a line's card: a name with its amount, a word for what it is, and the amount before where something changes it.</summary>
public sealed partial class SheetPart : ViewModel
{
    public SheetPart(string name, string value, string note)
    {
        Name = name;
        Value = value;
        Note = note;
    }

    public string Name { get; }

    public string Value { get; }

    /// <summary>A word for what it is or why it does not count, such as PERK or NOT NOW; empty for none.</summary>
    public string Note { get; }

    /// <summary>What the value was, or is without it, shown before an arrow to it; empty where nothing changes.</summary>
    public string Before { get; set; } = string.Empty;

    /// <summary>Plain for what counts, own for what is had or met, open for what can be had now, shut for what does not count, short for what lacks.</summary>
    public SheetStandType Stand { get; set; }

    /// <summary>Whether it belongs to the row over it, and stands in from it.</summary>
    public bool IsUnder { get; set; }
}

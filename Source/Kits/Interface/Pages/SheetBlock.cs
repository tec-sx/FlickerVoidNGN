using System.Collections.Generic;

namespace Straylight.Kits.Interface.Pages;

/// <summary>A block of a line's card: a question the player has, such as where a number comes from, over the rows that answer it.</summary>
public sealed class SheetBlock
{
    internal SheetBlock(string heading)
    {
        Heading = heading;
    }

    public string Heading { get; }

    public List<SheetPart> Parts { get; } = new List<SheetPart>();

    public SheetPart Add(string name, string value, string note)
    {
        SheetPart part = new SheetPart(name, value, note);
        Parts.Add(part);
        return part;
    }
}

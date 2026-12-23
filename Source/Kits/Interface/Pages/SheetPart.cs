namespace Straylight.Kits.Interface.Pages;

/// <summary>A row of a line's card: what makes up its number, or what it costs, with a word where it does not count now.</summary>
public sealed class SheetPart
{
    public SheetPart(string name, string value, string note)
    {
        Name = name;
        Value = value;
        Note = note;
    }

    public string Name { get; }

    public string Value { get; }

    /// <summary>Why it does not count now, such as asleep; empty while it does.</summary>
    public string Note { get; }

    public bool IsCounted
    {
        get
        {
            return Note.Length == 0;
        }
    }
}

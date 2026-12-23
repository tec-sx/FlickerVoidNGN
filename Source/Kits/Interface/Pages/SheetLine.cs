using System.Collections.Generic;
using System.ComponentModel;

namespace Straylight.Kits.Interface.Pages;

/// <summary>
/// A line of a sheet page: an attribute with its number, a perk or an ability with how it stands. Chosen, its card tells the rest:
/// what it is, what makes it up, why it can't be taken, and what can be done with it.
/// </summary>
public sealed class SheetLine : Model
{
    private static readonly PropertyChangedEventArgs ChosenChanged = new PropertyChangedEventArgs(nameof(IsChosen));

    private readonly SheetContent _page;
    private bool _chosen;

    internal SheetLine(SheetContent page, object subject, string heading, string name, string value)
    {
        _page = page;
        Subject = subject;
        Heading = heading;
        Name = name;
        Value = value;
    }

    /// <summary>What the game's line is of, such as the attribute's definition.</summary>
    public object Subject { get; }

    /// <summary>The group's name over its first line; empty on the others.</summary>
    public string Heading { get; }

    public string Name { get; }

    /// <summary>Its number, or a word for how it stands.</summary>
    public string Value { get; }

    /// <summary>How full its bar is, from 0 to 1; under 0 it has none.</summary>
    public float Share { get; set; } = -1;

    public bool HasShare
    {
        get
        {
            return Share >= 0;
        }
    }

    public SheetStandType Stand { get; set; }

    public string Description { get; set; } = string.Empty;

    /// <summary>Why it can't be taken or used now; empty when it can.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>What its button does, such as Learn; empty for none.</summary>
    public string Action { get; set; } = string.Empty;

    public List<SheetPart> Parts { get; } = new List<SheetPart>();

    public bool HasParts
    {
        get
        {
            return Parts.Count > 0;
        }
    }

    public bool IsChosen
    {
        get
        {
            return _chosen;
        }

        set
        {
            if (value)
            {
                _page.Choose(this);
            }
        }
    }

    internal void SetChosen(bool chosen)
    {
        Set(ref _chosen, chosen, ChosenChanged);
    }
}

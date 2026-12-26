using System;
using System.Collections.Generic;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Pages;

/// <summary>
/// A page of lines in groups with a card of the one chosen (Pages/Sheet.slview): the character's attributes with what makes up each,
/// or perks and abilities with which are had, can be learned, and why the others can't. The game's <see cref="SheetSource"/> lays its
/// lines as it shows.
/// </summary>
public sealed partial class SheetContent : MenuContent
{
    private readonly SheetSource _source;
    private string _heading = string.Empty;
    private SheetLine? _card;

    public SheetContent(SheetSource source)
    {
        _source = source;
    }

    public List<SheetLine> Lines { get; } = new List<SheetLine>();

    /// <summary>The line the card tells of, the one in focus last; null on an empty page.</summary>
    public SheetLine? Card
    {
        get
        {
            return _card;
        }
        set
        {
            if (value is null || value == _card)
            {
                return;
            }

            if (_card is not null)
            {
                _card.IsChosen = false;
            }

            _card = value;
            value.IsChosen = true;
            Changed();
        }
    }

    /// <summary>Adds a line at the end, for the source to fill further; the group's name shows over the first of those in a row that have it.</summary>
    /// <param name="subject">What the line is of, by which it stays chosen when the page is filled again.</param>
    public SheetLine Add(object subject, string group, string name, string value)
    {
        string heading = string.Empty;
        if (!string.Equals(group, _heading, StringComparison.Ordinal))
        {
            heading = group;
            _heading = group;
        }

        SheetLine line = new SheetLine(subject, heading, name, value);
        Lines.Add(line);
        return line;
    }

    public override void Show()
    {
        Fill();
    }

    /// <summary>Does what the card's button says, and fills the page again.</summary>
    public void Act()
    {
        if (_card is null || _card.Action.Length == 0)
        {
            return;
        }

        _source.Act(_card);
        Fill();
    }

    private void Fill()
    {
        object? chosen = null;
        if (_card is not null)
        {
            chosen = _card.Subject;
        }

        Lines.Clear();
        _heading = string.Empty;
        _card = null;
        _source.Fill(this);
        if (Lines.Count > 0)
        {
            Card = Lines[0];
        }

        for (int i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Subject == chosen)
            {
                Card = Lines[i];
            }
        }

        Changed();
    }
}

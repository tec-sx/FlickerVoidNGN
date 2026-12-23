using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Pages;

/// <summary>
/// A page of lines in groups with a card of the one chosen (Views/Pages/SheetView.xaml): the character's attributes with what makes
/// up each, or perks and abilities with which are had, can be learned, and why the others can't. The game's <see cref="SheetSource"/>
/// lays its lines as it shows.
/// </summary>
public sealed class SheetContent : MenuContent
{
    private static readonly PropertyChangedEventArgs CardChanged = new PropertyChangedEventArgs(nameof(Card));

    private readonly SheetSource _source;
    private readonly UICommand _act;
    private string _heading = string.Empty;
    private SheetLine? _card;
    private object? _focused;

    public SheetContent(SheetSource source)
    {
        _source = source;
        _act = new UICommand(Act);
    }

    public ObservableCollection<SheetLine> Lines { get; } = new ObservableCollection<SheetLine>();

    /// <summary>The line the card tells of; null on an empty page.</summary>
    public SheetLine? Card
    {
        get
        {
            return _card;
        }
    }

    public UICommand ActCommand
    {
        get
        {
            return _act;
        }
    }

    /// <summary>The line in focus, told by the view; it is chosen.</summary>
    public object? Focused
    {
        get
        {
            return _focused;
        }

        set
        {
            _focused = value;
            SheetLine? line = value as SheetLine;
            if (line is not null)
            {
                Choose(line);
            }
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

        SheetLine line = new SheetLine(this, subject, heading, name, value);
        Lines.Add(line);
        return line;
    }

    public override void Show()
    {
        Fill();
    }

    internal void Choose(SheetLine line)
    {
        if (_card == line)
        {
            return;
        }

        if (_card is not null)
        {
            _card.SetChosen(false);
        }

        _card = line;
        line.SetChosen(true);
        Notify(CardChanged);
    }

    private void Act()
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
        for (int i = 0; i < Lines.Count; i++)
        {
            if (Lines[i].Subject == chosen)
            {
                Choose(Lines[i]);
                return;
            }
        }

        if (Lines.Count > 0)
        {
            Choose(Lines[0]);
            return;
        }

        Notify(CardChanged);
    }
}

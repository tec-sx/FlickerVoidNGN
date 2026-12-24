using System;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Title;

/// <summary>One of the big choices of the GAME page: its number, its name, the line under it and what it does.</summary>
public sealed partial class TitleAction : ViewModel
{
    private readonly Action _take;
    private bool _isEnabled = true;

    public TitleAction(string number, LocalizedText title, LocalizedText line, Action take)
    {
        Number = number;
        Title = title;
        Line = line;
        _take = take;
    }

    public string Number { get; }

    public LocalizedText Title { get; }

    public LocalizedText Line { get; }

    /// <summary>Off, it can't be taken, as Continue without a save.</summary>
    public bool IsEnabled
    {
        get
        {
            return _isEnabled;
        }
        set
        {
            Set(ref _isEnabled, value);
        }
    }

    public void Take()
    {
        _take();
    }
}

using System;
using Straylight.Framework.Elements.Models;

namespace Straylight.Kits.Interface.Hud;

/// <summary>The odds of a check beside an offer or a choice, <c>PERSUASION 58 %</c>.</summary>
public sealed partial class OddsModel : ViewModel
{
    private string _name = string.Empty;
    private int _percent;

    /// <summary>What is rolled, in capitals; empty where nothing is.</summary>
    public string Name
    {
        get
        {
            return _name;
        }
    }

    public int Percent
    {
        get
        {
            return _percent;
        }
    }

    /// <param name="odds">From 0 to 1.</param>
    public void Show(string name, float odds)
    {
        if (!string.Equals(name, _name, StringComparison.OrdinalIgnoreCase))
        {
            string capitals = name.ToUpperInvariant();
            Set(ref _name, capitals);
        }

        int percent = (int)MathF.Round(odds * 100);
        Set(ref _percent, percent);
    }

    public void Hide()
    {
        Set(ref _name, string.Empty);
    }
}

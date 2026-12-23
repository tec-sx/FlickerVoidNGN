using System;
using System.ComponentModel;
using System.Globalization;

namespace Straylight.Kits.Interface.Hud;

/// <summary>The odds of a check beside an offer or a choice (<c>PERSUASION 58 %</c>), shown by the kit's template; its words are made only as they change.</summary>
public sealed class OddsModel : Model
{
    private static readonly PropertyChangedEventArgs TextChanged = new PropertyChangedEventArgs(nameof(Text));

    private string _text = string.Empty;
    private string _name = string.Empty;
    private int _percent = -1;

    /// <summary>Empty where nothing is rolled.</summary>
    public string Text
    {
        get
        {
            return _text;
        }
    }

    /// <param name="odds">From 0 to 1.</param>
    public void Show(string name, float odds)
    {
        int percent = (int)MathF.Round(odds * 100);
        if (percent == _percent && string.Equals(name, _name, StringComparison.Ordinal))
        {
            return;
        }

        _percent = percent;
        _name = name;
        string words = name.ToUpperInvariant() + " " + percent.ToString(CultureInfo.InvariantCulture) + " %";
        Set(ref _text, words, TextChanged);
    }

    public void Hide()
    {
        _percent = -1;
        Set(ref _text, string.Empty, TextChanged);
    }
}

using System;
using System.ComponentModel;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// A row of a settings part, as the old game drew it, over the Framework's <see cref="SettingRow"/>: a switch, a choice or an amount,
/// each a slider whose value is the row's, and the card of the row chosen (what it does, what it costs, what it needs, the game
/// without it). A row that needs another setting on is off while that one is off.
/// </summary>
public sealed class SettingLine : Model
{
    private static readonly PropertyChangedEventArgs AllChanged = new PropertyChangedEventArgs(string.Empty);

    /// <summary>How many marks a cost has.</summary>
    public const int CostMarks = 3;

    private readonly ConfigVariable? _needsOn;
    private readonly ConfigVariable? _needsNot;
    private readonly string _needsNotValue;
    private bool _enabled = true;

    public SettingLine(SettingRow row, TextManager texts, int cost, LocalizedText costLine, LocalizedText needs, LocalizedText without)
        : this(row, texts, cost, costLine, needs, without, null, null, string.Empty)
    {
    }

    /// <summary>A row that is off unless <paramref name="needsOn"/> is on and <paramref name="needsNot"/> is not <paramref name="needsNotValue"/>.</summary>
    public SettingLine(
        SettingRow row,
        TextManager texts,
        int cost,
        LocalizedText costLine,
        LocalizedText needs,
        LocalizedText without,
        ConfigVariable? needsOn,
        ConfigVariable? needsNot,
        string needsNotValue)
    {
        Row = row;
        _needsOn = needsOn;
        _needsNot = needsNot;
        _needsNotValue = needsNotValue;
        CostPips = new bool[CostMarks];
        for (int i = 0; i < CostPips.Length; i++)
        {
            CostPips[i] = i < cost;
        }

        CostLine = Read(texts, in costLine);
        Needs = Read(texts, in needs);
        Without = Read(texts, in without);
        On = texts.Get(in SettingTexts.On);
        Off = texts.Get(in SettingTexts.Off);
        row.PropertyChanged += OnRowChanged;
        _enabled = ReadEnabled();
    }

    public SettingRow Row { get; }

    /// <summary>Whether a change of it asks to be kept, as the window's do: unkept, it goes back after a while.</summary>
    public bool AsksToKeep { get; set; }

    public string Name
    {
        get
        {
            return Row.NameText;
        }
    }

    /// <summary>The card's heading: its name in capitals.</summary>
    public string Heading
    {
        get
        {
            return Row.NameText.ToUpperInvariant();
        }
    }

    public string Description
    {
        get
        {
            return Row.AboutText;
        }
    }

    public bool IsSwitch
    {
        get
        {
            return Row.IsSwitch;
        }
    }

    public bool IsChoice
    {
        get
        {
            return Row.IsChoice;
        }
    }

    public bool IsAmount
    {
        get
        {
            return Row.IsAmount;
        }
    }

    public string ValueText
    {
        get
        {
            return Row.ValueText;
        }
    }

    public string On { get; }

    public string Off { get; }

    public bool[] CostPips { get; }

    public string CostLine { get; }

    public string Needs { get; }

    public string Without { get; }

    public bool IsEnabled
    {
        get
        {
            return _enabled;
        }
    }

    public float Minimum
    {
        get
        {
            if (Row.IsAmount)
            {
                return Row.Minimum;
            }

            return 0;
        }
    }

    public float Maximum
    {
        get
        {
            if (Row.IsAmount)
            {
                return Row.Maximum;
            }

            if (Row.IsChoice)
            {
                return Math.Max(0, Row.Choices.Count - 1);
            }

            return 1;
        }
    }

    public float Step
    {
        get
        {
            if (Row.IsAmount)
            {
                return Row.Step;
            }

            return 1;
        }
    }

    /// <summary>The slider's value: a switch's 0 or 1, a choice's place, an amount; set, it sets the variable.</summary>
    public float Value
    {
        get
        {
            if (Row.IsSwitch)
            {
                if (Row.IsOn)
                {
                    return 1;
                }

                return 0;
            }

            if (Row.IsChoice)
            {
                return Math.Max(0, Row.Choice);
            }

            return Row.Amount;
        }
        set
        {
            if (!_enabled)
            {
                return;
            }

            if (Row.IsSwitch)
            {
                Row.IsOn = value >= 0.5f;
            }
            else if (Row.IsChoice)
            {
                Row.Choice = (int)MathF.Round(value);
            }
            else
            {
                Row.Amount = value;
            }
        }
    }

    /// <summary>Reads its row back and whether what it needs is on; the page calls it each frame while it shows.</summary>
    public void Refresh()
    {
        Row.Refresh();
        bool enabled = ReadEnabled();
        if (enabled != _enabled)
        {
            _enabled = enabled;
            Notify(AllChanged);
        }
    }

    private bool ReadEnabled()
    {
        if (_needsOn is not null && !_needsOn.Boolean)
        {
            return false;
        }

        if (_needsNot is not null && string.Equals(_needsNot.Text, _needsNotValue, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs changed)
    {
        Notify(AllChanged);
    }

    private static string Read(TextManager texts, in LocalizedText text)
    {
        if (text.IsEmpty)
        {
            return string.Empty;
        }

        return texts.Get(in text);
    }
}

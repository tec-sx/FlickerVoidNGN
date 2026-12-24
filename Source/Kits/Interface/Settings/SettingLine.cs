using System;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// A row of a settings part and its card: the Framework's <see cref="SettingRow"/> with what it costs, what it needs and the game
/// without it. A row that needs another setting on is off while that one is off.
/// </summary>
public sealed partial class SettingLine : ViewModel
{
    private readonly ConfigVariable? _needsOn;
    private readonly ConfigVariable? _needsNot;
    private readonly string[] _needsNotValues;
    private bool _enabled;

    public SettingLine(SettingRow row, int cost, LocalizedText costLine, LocalizedText needs, LocalizedText without)
        : this(row, cost, costLine, needs, without, null, null, Array.Empty<string>())
    {
    }

    /// <summary>A row that is off unless <paramref name="needsOn"/> is on and <paramref name="needsNot"/> is none of <paramref name="needsNotValues"/>.</summary>
    /// <param name="cost">Marks of three.</param>
    public SettingLine(
        SettingRow row,
        int cost,
        LocalizedText costLine,
        LocalizedText needs,
        LocalizedText without,
        ConfigVariable? needsOn,
        ConfigVariable? needsNot,
        string[] needsNotValues)
    {
        Row = row;
        _needsOn = needsOn;
        _needsNot = needsNot;
        _needsNotValues = needsNotValues;
        Cost = cost;
        CostLine = costLine;
        Needs = needs;
        Without = without;
        _enabled = ReadEnabled();
    }

    public SettingRow Row { get; }

    /// <summary>Whether a change of it asks to be kept, as the window's do: unkept, it goes back after a while.</summary>
    public bool AsksToKeep { get; set; }

    /// <summary>What it costs the computer, from 0 to 3.</summary>
    public int Cost { get; }

    public LocalizedText CostLine { get; }

    public LocalizedText Needs { get; }

    public LocalizedText Without { get; }

    public bool IsEnabled
    {
        get
        {
            return _enabled;
        }
    }

    /// <summary>Reads its row back and whether what it needs is on; the page calls it each frame while it shows.</summary>
    public void Refresh()
    {
        Row.Refresh();
        bool enabled = ReadEnabled();
        Set(ref _enabled, enabled);
    }

    private bool ReadEnabled()
    {
        if (_needsOn is not null && !_needsOn.Boolean)
        {
            return false;
        }

        return _needsNot is null || Array.IndexOf(_needsNotValues, _needsNot.Text) < 0;
    }
}

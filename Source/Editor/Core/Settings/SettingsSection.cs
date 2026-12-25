using System.Collections.Generic;

namespace Straylight.Editor.Core.Settings;

/// <summary>A collapsible part of a category's page, filled with rows by the tool that added it.</summary>
public sealed class SettingsSection
{
    private readonly string _name;
    private readonly List<ISettingsRow> _rows = new List<ISettingsRow>();

    public SettingsSection(string name)
    {
        _name = name;
    }

    public string Name
    {
        get { return _name; }
    }

    public IReadOnlyList<ISettingsRow> Rows
    {
        get { return _rows; }
    }

    /// <summary>Whether the section is open on its page.</summary>
    public bool IsExpanded { get; set; } = true;

    public void Add(ISettingsRow row)
    {
        _rows.Add(row);
    }
}

using System;
using System.Collections.Generic;

namespace Straylight.Editor.Core.Settings;

/// <summary>
/// One category of a settings tab, listed down its side, whose page shows its sections: the tool that added it names it, gives its
/// icon, says where it is kept and how it is put back to its defaults; other tools may add sections to it.
/// </summary>
public sealed class SettingsCategory
{
    private readonly SettingsScope _scope;
    private readonly string _name;
    private readonly string _icon;
    private readonly List<SettingsSection> _sections = new List<SettingsSection>();
    private readonly List<Action> _resets = new List<Action>();

    public SettingsCategory(SettingsScope scope, string name, string icon)
    {
        _scope = scope;
        _name = name;
        _icon = icon;
    }

    public SettingsScope Scope
    {
        get { return _scope; }
    }

    public string Name
    {
        get { return _name; }
    }

    /// <summary>The icon's name in the shell's icon set.</summary>
    public string Icon
    {
        get { return _icon; }
    }

    public IReadOnlyList<SettingsSection> Sections
    {
        get { return _sections; }
    }

    /// <summary>Where the category's settings are kept, under its page; empty when nothing says.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Whether Reset to defaults has anything to put back.</summary>
    public bool CanReset
    {
        get { return _resets.Count > 0; }
    }

    /// <summary>The section with the name, added at the end when the category has none yet.</summary>
    public SettingsSection GetSection(string name)
    {
        for (int index = 0; index < _sections.Count; index++)
        {
            if (_sections[index].Name == name)
            {
                return _sections[index];
            }
        }

        SettingsSection section = new SettingsSection(name);
        _sections.Add(section);
        return section;
    }

    /// <summary>Adds what Reset to defaults does for the sections a tool added.</summary>
    public void AddReset(Action reset)
    {
        _resets.Add(reset);
    }

    public void Reset()
    {
        for (int index = 0; index < _resets.Count; index++)
        {
            _resets[index]();
        }
    }

    /// <summary>Shows every row again.</summary>
    public void Refresh()
    {
        for (int section = 0; section < _sections.Count; section++)
        {
            IReadOnlyList<ISettingsRow> rows = _sections[section].Rows;
            for (int row = 0; row < rows.Count; row++)
            {
                rows[row].Refresh();
            }
        }
    }
}

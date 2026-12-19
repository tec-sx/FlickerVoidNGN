using System.Collections.Generic;

namespace Straylight.Editor.Core.Settings;

/// <summary>The categories of both settings tabs, as the tools added them: the first tool to name a category makes it.</summary>
public sealed class SettingsPages
{
    private readonly List<SettingsCategory> _editor = new List<SettingsCategory>();
    private readonly List<SettingsCategory> _project = new List<SettingsCategory>();

    /// <summary>The tab's categories, in the order added.</summary>
    public IReadOnlyList<SettingsCategory> GetCategories(SettingsScope scope)
    {
        if (scope == SettingsScope.Editor)
        {
            return _editor;
        }

        return _project;
    }

    /// <summary>The tab's category with the name, made with the icon when no tool made it yet.</summary>
    public SettingsCategory GetCategory(SettingsScope scope, string name, string icon)
    {
        List<SettingsCategory> categories = _project;
        if (scope == SettingsScope.Editor)
        {
            categories = _editor;
        }

        for (int index = 0; index < categories.Count; index++)
        {
            if (categories[index].Name == name)
            {
                return categories[index];
            }
        }

        SettingsCategory category = new SettingsCategory(scope, name, icon);
        categories.Add(category);
        return category;
    }

    /// <summary>Shows every row of both tabs again.</summary>
    public void Refresh()
    {
        for (int index = 0; index < _editor.Count; index++)
        {
            _editor[index].Refresh();
        }

        for (int index = 0; index < _project.Count; index++)
        {
            _project[index].Refresh();
        }
    }
}

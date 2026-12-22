using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Viewports;

/// <summary>A group of View settings whose search-time disclosure never changes its browsing fold.</summary>
public sealed partial class ViewSettingsGroup : ObservableObject
{
    private readonly string _path;
    private readonly bool _hasCanvas;
    private readonly List<ViewSettingsRow> _rows = new List<ViewSettingsRow>();
    private readonly List<ViewSettingsGroup> _children = new List<ViewSettingsGroup>();
    private bool _filtering;
    private bool _fold;

    internal ViewSettingsGroup(string title, string icon, string summary, string parent = "", bool canvas = false)
    {
        Title = title;
        Icon = icon;
        Summary = summary;
        _path = parent + " " + title;
        _hasCanvas = canvas;
        ShowsCanvas = canvas;
    }

    public string Title { get; }
    public string Icon { get; }
    public IReadOnlyList<ViewSettingsRow> Rows => _rows;
    public IReadOnlyList<ViewSettingsGroup> Children => _children;

    [ObservableProperty]
    public partial string Summary { get; internal set; }

    [ObservableProperty]
    public partial bool ShowsCanvas { get; private set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; private set; } = true;

    internal void Add(FieldViewModel field, string? label = null, string? unit = null)
    {
        field.Unit = unit;
        ViewSettingsRow row = new ViewSettingsRow(field, label ?? field.Label, _path);
        _rows.Add(row);
    }

    internal ViewSettingsGroup Section(string title, string icon, string summary)
    {
        ViewSettingsGroup child = new ViewSettingsGroup(title, icon, summary, _path);
        _children.Add(child);
        return child;
    }

    internal void Filter(string[] terms, bool showChannels)
    {
        if (!_filtering)
        {
            _fold = IsExpanded;
        }

        ShowsCanvas = _hasCanvas && ViewSettingsRow.Matches("General Show canvas viewport preview", terms);
        bool found = ShowsCanvas;
        foreach (ViewSettingsRow row in _rows)
        {
            row.Filter(terms, _filtering, showChannels);
            found |= row.IsVisible;
        }

        foreach (ViewSettingsGroup child in _children)
        {
            child.Filter(terms, showChannels);
            found |= child.IsVisible;
        }

        _filtering = terms.Length != 0;
        IsVisible = found;
        IsExpanded = _filtering ? found : _fold;
    }

    internal bool Reveal(FieldViewModel field)
    {
        foreach (ViewSettingsRow row in _rows)
        {
            if (row.Field == field)
            {
                IsExpanded = true;
                return true;
            }
        }

        foreach (ViewSettingsGroup child in _children)
        {
            if (child.Reveal(field))
            {
                IsExpanded = true;
                return true;
            }
        }

        return false;
    }

    internal void RestoreFold(ViewSettingsGroup previous)
    {
        IsExpanded = previous._filtering ? previous._fold : previous.IsExpanded;
        for (int index = 0; index < _rows.Count; index++)
        {
            _rows[index].RestoreFold(previous.Rows[index], previous._filtering);
        }

        for (int index = 0; index < _children.Count; index++)
        {
            _children[index].RestoreFold(previous.Children[index]);
        }
    }
}

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Menus;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// A binding in the Timelines view's preview bar: the level's entity it is shown with, picked from those that fit it; a named
/// binding's is fixed, the one it names. Over twelve choices it is picked from a searched menu grouped by placed entity (rules R9, R10).
/// </summary>
public sealed partial class TimelinePreviewBinding : ObservableObject
{
    /// <summary>The most choices a combo box lists; more are searched.</summary>
    public const int MostListed = 12;

    private readonly Action<TimelinePreviewBinding> _changed;

    public TimelinePreviewBinding(string name, string icon, IReadOnlyList<TimelineChoice> choices, TimelineChoice? chosen, bool isFixed, Action<TimelinePreviewBinding> changed)
    {
        Name = name;
        Icon = icon;
        Choices = choices;
        IsFixed = isFixed;
        Chosen = chosen;
        _changed = changed;
        List<MenuChoice> menu = [];
        foreach (TimelineChoice choice in choices)
        {
            TimelineChoice picked = choice;
            string label = choice.Part.Length > 0 ? choice.Part : choice.Entity;
            menu.Add(new MenuChoice(label, () => Chosen = picked, choice.Entity));
        }

        Menu = menu;
    }

    public string Name { get; }

    public string Icon { get; }

    public IReadOnlyList<TimelineChoice> Choices { get; }

    public bool IsFixed { get; }

    /// <summary>Whether it has more choices than a combo box lists.</summary>
    public bool IsLong => Choices.Count > MostListed;

    /// <summary>Whether it is picked from a combo box: not fixed, and with few choices.</summary>
    public bool IsListed => !IsFixed && !IsLong;

    /// <summary>Whether it is picked from the searched menu: not fixed, and with many choices.</summary>
    public bool IsSearched => !IsFixed && IsLong;

    /// <summary>The choices as a menu's rows, each under its placed entity, a part by its id.</summary>
    public IReadOnlyList<MenuChoice> Menu { get; }

    [ObservableProperty]
    public partial TimelineChoice? Chosen { get; set; }

    partial void OnChosenChanged(TimelineChoice? value)
    {
        if (value is not null && _changed is not null)
        {
            _changed(this);
        }
    }
}

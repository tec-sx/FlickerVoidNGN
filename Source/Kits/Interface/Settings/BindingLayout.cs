using System.Collections.Generic;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// How the game lays out KEY BINDINGS before the kit starts: up to three columns, each a title and the actions the player may bind
/// there, by id, and the names it gives actions in place of their ids in words.
/// </summary>
public sealed class BindingLayout
{
    private readonly List<LocalizedText> _titles = new List<LocalizedText>();
    private readonly List<string[]> _actions = new List<string[]>();
    private readonly Dictionary<string, LocalizedText> _names = new Dictionary<string, LocalizedText>();

    public int GroupCount
    {
        get
        {
            return _titles.Count;
        }
    }

    public void AddGroup(LocalizedText title, string[] actions)
    {
        _titles.Add(title);
        _actions.Add(actions);
    }

    /// <summary>Names an action, such as <c>Input.Point</c> as "Walk to, use".</summary>
    public void Name(string action, LocalizedText name)
    {
        _names[action] = name;
    }

    public LocalizedText GetTitle(int group)
    {
        return _titles[group];
    }

    public string[] GetActions(int group)
    {
        return _actions[group];
    }

    public bool TryGetName(string action, out LocalizedText name)
    {
        return _names.TryGetValue(action, out name);
    }
}

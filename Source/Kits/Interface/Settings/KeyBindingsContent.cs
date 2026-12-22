using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// The settings' KEY BINDINGS, as the old game had them: the actions the player may bind in up to three columns, each row with its
/// keys. Choosing a row listens for a key for each of its ways in turn while the game reads no action: Back's key keeps the old one, a
/// key another action takes where this one is read too names that action and waits on, and any other is bound at once. The default
/// action puts the row in focus back to the game's keys, and the player's bindings are saved as it hides.
/// </summary>
public sealed class KeyBindingsContent : MenuContent
{
    public const int MaxGroups = 3;

    private static readonly PropertyChangedEventArgs FocusedChanged = new PropertyChangedEventArgs(nameof(Focused));

    private readonly ActionManager _input;
    private readonly TagRegistry _tags;
    private readonly TextManager _texts;
    private readonly Tag _back;
    private readonly Tag _default;
    private readonly BindingLayout _layout;
    private readonly BindingLine[] _all;
    private BindingLine? _listening;
    private BindingLine? _focused;
    private bool _changed;

    /// <summary>Makes the columns the game laid out, or, with none, one for each of the map's first three contexts.</summary>
    public KeyBindingsContent(Game game, ActionManager input, Tag back, Tag reset, BindingLayout layout)
    {
        _input = input;
        _tags = game.Tags;
        _texts = game.Texts;
        _back = back;
        _default = reset;
        _layout = layout;
        List<BindingGroup> groups = new List<BindingGroup>();
        List<BindingLine> all = new List<BindingLine>();
        if (layout.GroupCount > 0)
        {
            for (int i = 0; i < layout.GroupCount && groups.Count < MaxGroups; i++)
            {
                LocalizedText named = layout.GetTitle(i);
                string title = _texts.Get(in named);
                string[] actions = layout.GetActions(i);
                Tag[] tags = Find(actions);
                AddGroup(groups, all, title, tags);
            }
        }
        else
        {
            MakeGroupsByContext(groups, all);
        }

        Groups = groups.ToArray();
        _all = all.ToArray();
    }

    /// <summary>The columns, each with the rows of the actions the map has.</summary>
    public BindingGroup[] Groups { get; }

    /// <summary>How many rows it has; with none the part can't be opened.</summary>
    public int Count
    {
        get
        {
            return _all.Length;
        }
    }

    /// <summary>The row listening for a key, or null.</summary>
    public BindingLine? Listening
    {
        get
        {
            return _listening;
        }
    }

    /// <summary>The row in focus in the view, handed over by its focused item; the default action puts it back.</summary>
    public object? Focused
    {
        get
        {
            return _focused;
        }
        set
        {
            BindingLine? line = value as BindingLine;
            if (line is not null && line != _focused)
            {
                _focused = line;
                Notify(FocusedChanged);
            }
        }
    }

    /// <summary>Listens for a key for the row's first way, in place of any row listening.</summary>
    public void Listen(BindingLine line)
    {
        StopListening();
        _listening = line;
        _focused = line;
        line.StartListening();
        _input.Listen();
    }

    public override void Show()
    {
        Refresh();
    }

    public override void Refresh()
    {
        InputMap map = _input.Map;
        for (int i = 0; i < _all.Length; i++)
        {
            _all[i].Show(map, _input.Hints);
        }
    }

    /// <summary>Hears the key pressed while a row listens; otherwise the default action puts the row in focus back.</summary>
    public override void Read(ActionManager actions)
    {
        if (_listening is not null)
        {
            Hear(_listening, actions.Heard);
            return;
        }

        if (!_default.IsNone && _focused is not null && actions.WasPressed(_default))
        {
            _changed = true;
            _input.Bindings.Reset(_focused.Action);
        }
    }

    /// <summary>Stops listening, keeping the old key, in place of the menu going back.</summary>
    public override bool HandleBack()
    {
        if (_listening is null)
        {
            return false;
        }

        StopListening();
        return true;
    }

    /// <summary>Stops listening, keeping the old key, and saves what the player bound while it showed.</summary>
    public override void Hide()
    {
        StopListening();
        if (!_changed)
        {
            return;
        }

        _changed = false;
        _input.Bindings.Save();
    }

    private void Hear(BindingLine line, InputBinding heard)
    {
        if (heard.IsNone)
        {
            return;
        }

        if (IsBacksKey(in heard))
        {
            StopListening();
            return;
        }

        if (!_input.Bindings.CanBind(line.Action, in heard))
        {
            _input.Listen();
            return;
        }

        Tag clash = _input.Map.FindClash(line.Action, in heard);
        if (!clash.IsNone)
        {
            string name = NameOf(clash);
            line.ShowClash(name);
            _input.Listen();
            return;
        }

        _changed = true;
        Vector2 way = line.Ways[line.Way];
        _input.Bindings.Bind(line.Action, way, in heard);
        line.Show(_input.Map, _input.Hints);
        if (!line.NextWay())
        {
            StopListening();
            return;
        }

        _input.Listen();
    }

    private bool IsBacksKey(in InputBinding heard)
    {
        ActionBindings? back = _input.Map.FindAction(_back);
        if (back is null)
        {
            return false;
        }

        for (int i = 0; i < back.Bindings.Count; i++)
        {
            InputBinding binding = back.Bindings[i];
            if (binding.SharesInput(in heard))
            {
                return true;
            }
        }

        return false;
    }

    private void StopListening()
    {
        if (_listening is null)
        {
            return;
        }

        BindingLine line = _listening;
        _listening = null;
        line.StopListening();
        _input.StopListening();
    }

    private Tag[] Find(string[] names)
    {
        List<Tag> found = new List<Tag>();
        for (int i = 0; i < names.Length; i++)
        {
            Tag tag;
            if (_tags.TryGet(names[i], out tag))
            {
                found.Add(tag);
            }
        }

        return found.ToArray();
    }

    /// <summary>A column for each context of the map, in its order, each action under the first that reads it.</summary>
    private void MakeGroupsByContext(List<BindingGroup> groups, List<BindingLine> all)
    {
        List<InputContext> contexts = _input.Bindings.Project.Contexts;
        List<Tag> placed = new List<Tag>();
        for (int i = 0; i < contexts.Count && groups.Count < MaxGroups; i++)
        {
            InputContext context = contexts[i];
            List<Tag> tags = new List<Tag>();
            for (int j = 0; j < context.Actions.Count; j++)
            {
                Tag action = context.Actions[j];
                if (!placed.Contains(action) && !IsMenusOwn(action))
                {
                    placed.Add(action);
                    tags.Add(action);
                }
            }

            string leaf = LeafOf(context.Context);
            LocalizedText title = new LocalizedText(_tags.GetName(context.Context), leaf.ToUpperInvariant(), null);
            string shown = _texts.Get(in title);
            Tag[] array = tags.ToArray();
            AddGroup(groups, all, shown, array);
        }
    }

    /// <summary>Whether the action is one of the menus' own keys (moving, choosing, the sections), which nobody may unbind their way out of.</summary>
    private bool IsMenusOwn(Tag action)
    {
        string id = _tags.GetName(action);
        if (string.Equals(id, InterfaceKit.AcceptAction, StringComparison.Ordinal) ||
            string.Equals(id, InterfaceKit.NavigateAction, StringComparison.Ordinal) ||
            string.Equals(id, InterfaceKit.DefaultAction, StringComparison.Ordinal))
        {
            return true;
        }

        for (int i = 0; i < InterfaceKit.SectionActions.Length; i++)
        {
            if (string.Equals(id, InterfaceKit.SectionActions[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void AddGroup(List<BindingGroup> groups, List<BindingLine> all, string title, Tag[] actions)
    {
        InputMap project = _input.Bindings.Project;
        List<BindingLine> lines = new List<BindingLine>();
        for (int i = 0; i < actions.Length; i++)
        {
            ActionBindings? bound = project.FindAction(actions[i]);
            if (bound is null)
            {
                continue;
            }

            Vector2[] ways = WaysOf(bound);
            if (ways.Length == 0)
            {
                continue;
            }

            string name = NameOf(actions[i]);
            BindingLine line = new BindingLine(this, actions[i], name, ways, _texts);
            lines.Add(line);
            all.Add(line);
        }

        if (lines.Count > 0)
        {
            BindingLine[] array = lines.ToArray();
            groups.Add(new BindingGroup(title, array));
        }
    }

    /// <summary>The ways the map binds an action with keys and buttons, in its order.</summary>
    private static Vector2[] WaysOf(ActionBindings action)
    {
        List<Vector2> ways = new List<Vector2>();
        for (int i = 0; i < action.Bindings.Count; i++)
        {
            InputBinding binding = action.Bindings[i];
            if (binding.IsPressable && !ways.Contains(binding.Value))
            {
                ways.Add(binding.Value);
            }
        }

        return ways.ToArray();
    }

    /// <summary>The action's name: the game's, or keyed by its id, the last part of the id in words (<c>Input.NextPage</c>: "Next page").</summary>
    private string NameOf(Tag action)
    {
        string id = _tags.GetName(action);
        LocalizedText given;
        if (_layout.TryGetName(id, out given))
        {
            return _texts.Get(in given);
        }

        string leaf = LeafOf(action);
        string words = ToWords(leaf);
        LocalizedText text = new LocalizedText(id, words, null);
        return _texts.Get(in text);
    }

    private string LeafOf(Tag tag)
    {
        string id = _tags.GetName(tag);
        int dot = id.LastIndexOf('.');
        string leaf = id.Substring(dot + 1);
        if (leaf.Length > 0 && char.IsDigit(leaf[0]) && dot > 0)
        {
            int before = id.LastIndexOf('.', dot - 1);
            string parent = id.Substring(before + 1, dot - before - 1);
            leaf = parent + " " + leaf;
        }

        return leaf;
    }

    /// <summary>A capitalised id in words: "NextPage" as "Next page".</summary>
    private static string ToWords(string leaf)
    {
        Span<char> words = stackalloc char[leaf.Length * 2];
        int at = 0;
        for (int i = 0; i < leaf.Length; i++)
        {
            char letter = leaf[i];
            if (i > 0 && char.IsUpper(letter) && leaf[i - 1] != ' ')
            {
                words[at] = ' ';
                at++;
                letter = char.ToLowerInvariant(letter);
            }

            words[at] = letter;
            at++;
        }

        return new string(words.Slice(0, at));
    }
}

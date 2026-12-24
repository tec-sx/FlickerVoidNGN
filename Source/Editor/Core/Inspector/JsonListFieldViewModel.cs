using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Menus;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// A JSON list of objects. One of conditions or effects adds a rule by its kind and changes, moves and takes away each, wherever the
/// editor shows such a list: a component, a node of a flow, a definition. Another adds a copy of its last item.
/// </summary>
public sealed partial class JsonListFieldViewModel : FieldViewModel
{
    private readonly JsonFieldValue _list;
    private readonly FindContentFiles? _files;
    private readonly RuleValueRoot? _root;
    private readonly List<string> _kindNames = new List<string>();
    private readonly List<string> _kinds = new List<string>();

    /// <param name="root">Holds a definition's rules while they can't be read, and says why; null for JSON written as it is.</param>
    public JsonListFieldViewModel(JsonFieldValue list, FindContentFiles? files, RuleValueRoot? root = null)
        : base(list)
    {
        _list = list;
        _files = files;
        _root = root;
        FindKinds();
        if (root is not null && HasKinds && string.Equals(list.Key, "conditions", StringComparison.Ordinal))
        {
            JsonFieldValue mode = new JsonFieldValue(root, list.Label, new string[] { "mode" }, "all");
            Mode = (ChoiceFieldViewModel)FieldFactory.Create(mode, null);
        }
    }

    public ObservableCollection<FieldViewModel> Items { get; } = new ObservableCollection<FieldViewModel>();

    /// <summary>The kinds of rule the list takes, as they are shown; none for a list of other things.</summary>
    public IReadOnlyList<string> Kinds
    {
        get { return _kinds; }
    }

    public bool HasKinds
    {
        get { return _kinds.Count > 0; }
    }

    /// <summary>Whether all of a definition's conditions must hold or any is enough; null where the list can't say.</summary>
    public ChoiceFieldViewModel? Mode { get; }

    /// <summary>With one condition or none it makes no difference.</summary>
    public bool ShowsMode
    {
        get { return Mode is not null && Items.Count > 1; }
    }

    /// <summary>Why the rules can't be read yet, so the definition keeps those it had; empty when they can.</summary>
    [ObservableProperty]
    public partial string Problem { get; private set; } = string.Empty;

    public override bool IsNested
    {
        get { return true; }
    }

    /// <summary>The menu of kinds to add.</summary>
    public IReadOnlyList<MenuChoice> GetAddChoices()
    {
        List<MenuChoice> choices = new List<MenuChoice>();
        for (int i = 0; i < _kindNames.Count; i++)
        {
            KindAdder adder = new KindAdder(this, _kindNames[i]);
            choices.Add(new MenuChoice(_kinds[i], adder.Run));
        }

        return choices;
    }

    /// <summary>Adds an item at the end, a copy of the last one, or an empty object when the list is empty.</summary>
    [RelayCommand]
    public void Add()
    {
        JsonArray items = ReadCopy();
        JsonNode item = new JsonObject();
        if (items.Count > 0)
        {
            JsonNode? last = items[items.Count - 1];
            if (last is not null)
            {
                item = last.DeepClone();
            }
        }

        items.Add(item);
        Set(items);
    }

    /// <summary>Adds a rule of the kind at the end, all its fields as they are when left out.</summary>
    public void AddKind(string kind)
    {
        JsonObject rule = new JsonObject();
        rule.Add("type", kind);
        JsonArray items = ReadCopy();
        items.Add((JsonNode)rule);
        Set(items);
    }

    [RelayCommand]
    public void Remove(FieldViewModel? item)
    {
        int index = item is null ? -1 : Items.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        JsonArray items = ReadCopy();
        items.RemoveAt(index);
        Set(items);
    }

    /// <summary>Moves the rule by the places, down for more than 0; nothing past the list's ends.</summary>
    public void Move(FieldViewModel item, int by)
    {
        int index = Items.IndexOf(item);
        int next = index + by;
        if (index < 0 || next < 0 || next >= Items.Count)
        {
            return;
        }

        JsonArray items = ReadCopy();
        JsonNode? moved = items[index];
        items.RemoveAt(index);
        items.Insert(next, moved);
        Set(items);
    }

    /// <summary>Makes the rule one of the other kind; the fields that kind has too are kept.</summary>
    internal void ChangeKind(RuleFieldViewModel item, string kind)
    {
        int index = Items.IndexOf(item);
        RuleForm? form = _list.FindForm(kind);
        if (index < 0 || form is null)
        {
            return;
        }

        JsonArray items = ReadCopy();
        JsonObject? old = items[index] as JsonObject;
        JsonObject changed = new JsonObject();
        changed.Add("type", kind);
        foreach (KeyValuePair<string, JsonNode?> field in form.Defaults)
        {
            if (old is not null && old[field.Key] is JsonNode kept)
            {
                changed.Add(field.Key, kept.DeepClone());
            }
        }

        items[index] = changed;
        Set(items);
    }

    /// <summary>The kind as files write it, by how it is shown; null for none.</summary>
    internal string? FindKind(string? shown)
    {
        int index = shown is null ? -1 : _kinds.IndexOf(shown);
        if (index < 0)
        {
            return null;
        }

        return _kindNames[index];
    }

    /// <summary>Makes a field per item when the items or their kinds change, else shows each item's values.</summary>
    protected override void Show(object? value)
    {
        if (_root is not null)
        {
            Problem = _root.Problem;
        }

        if (Mode is not null)
        {
            Mode.Refresh();
        }

        List<JsonFieldValue> values = _list.GetItems();
        bool same = values.Count == Items.Count;
        for (int index = 0; same && index < values.Count; index++)
        {
            same = Items[index].Label == values[index].Label;
        }

        if (same)
        {
            for (int index = 0; index < Items.Count; index++)
            {
                Items[index].Refresh();
            }

            return;
        }

        Items.Clear();
        for (int index = 0; index < values.Count; index++)
        {
            Items.Add(CreateItem(values[index]));
        }

        OnPropertyChanged(nameof(ShowsMode));
    }

    private FieldViewModel CreateItem(JsonFieldValue value)
    {
        string? kind = ReadKind(value.Get() as JsonNode);
        if (HasKinds && kind is not null)
        {
            RuleFieldViewModel rule = new RuleFieldViewModel(value, kind, this, _files);
            rule.Refresh();
            return rule;
        }

        return FieldFactory.Create(value, _files);
    }

    // Conditions or effects by what the list holds, or, empty, by what it is called.
    private void FindKinds()
    {
        IReadOnlyDictionary<string, RuleForm>? forms = _list.Forms;
        if (forms is not null)
        {
            List<string> kinds = new List<string>(forms.Keys);
            ShowKinds(kinds);
            return;
        }

        RuleTypes? rules = _list.Rules;
        if (rules is null)
        {
            return;
        }

        IReadOnlyCollection<string>? names = null;
        JsonArray items = ReadCopy();
        string? first = null;
        if (items.Count > 0)
        {
            first = ReadKind(items[0]);
        }

        if (Holds(rules.ConditionNames, first) || (items.Count == 0 && _list.Key.EndsWith("onditions", StringComparison.Ordinal)))
        {
            names = rules.ConditionNames;
        }
        else if (Holds(rules.EffectNames, first) || (items.Count == 0 && _list.Key.EndsWith("ffects", StringComparison.Ordinal)))
        {
            names = rules.EffectNames;
        }

        if (names is not null)
        {
            ShowKinds(names);
        }
    }

    private void ShowKinds(IReadOnlyCollection<string> names)
    {
        _kindNames.AddRange(names);
        _kindNames.Sort(StringComparer.Ordinal);
        for (int i = 0; i < _kindNames.Count; i++)
        {
            _kinds.Add(DisplayNames.FromIdentifier(_kindNames[i]));
        }
    }

    private static bool Holds(IReadOnlyCollection<string> names, string? name)
    {
        if (name is null)
        {
            return false;
        }

        foreach (string held in names)
        {
            if (string.Equals(held, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string? ReadKind(JsonNode? item)
    {
        JsonObject? rule = item as JsonObject;
        JsonValue? type = null;
        if (rule is not null)
        {
            type = rule["type"] as JsonValue;
        }

        string? kind;
        if (type is null || !type.TryGetValue(out kind))
        {
            return null;
        }

        return kind;
    }

    private void Set(JsonArray items)
    {
        if (IsReadOnly)
        {
            return;
        }

        _list.Set(items);
        Refresh();
    }

    private JsonArray ReadCopy()
    {
        JsonArray? held = _list.Get() as JsonArray;
        if (held is null)
        {
            return new JsonArray();
        }

        return (JsonArray)held.DeepClone();
    }

    /// <summary>Adds a rule of its kind to its list, for the menu of kinds.</summary>
    private sealed class KindAdder
    {
        private readonly JsonListFieldViewModel _list;
        private readonly string _kind;

        public KindAdder(JsonListFieldViewModel list, string kind)
        {
            _list = list;
            _kind = kind;
        }

        public void Run()
        {
            _list.AddKind(_kind);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// One condition or effect of a list: its kind, which may be changed and keeps the fields the two share, and a field for all that the
/// kind takes, written once changed. It moves up and down in its list and is taken out of it.
/// </summary>
public sealed partial class RuleFieldViewModel : FieldViewModel
{
    private const string TypeKey = "type";

    private readonly JsonListFieldViewModel _list;

    public RuleFieldViewModel(JsonFieldValue rule, string kind, JsonListFieldViewModel list, FindContentFiles? files)
        : base(rule)
    {
        _list = list;
        KindName = kind;
        RuleForm? form = rule.Rules!.FindForm(kind);
        JsonObject? held = rule.Get() as JsonObject;
        List<string> keys = new List<string>();
        if (form is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> field in form.Defaults)
            {
                keys.Add(field.Key);
            }
        }

        if (held is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> field in held)
            {
                if (!keys.Contains(field.Key) && !string.Equals(field.Key, TypeKey, StringComparison.Ordinal))
                {
                    keys.Add(field.Key);
                }
            }
        }

        for (int i = 0; i < keys.Count; i++)
        {
            JsonNode? fallback = null;
            if (form is not null)
            {
                fallback = form.Defaults[keys[i]];
            }

            JsonFieldValue value = rule.GetChild(keys[i], fallback);
            FieldViewModel field = FieldFactory.Create(value, files);
            Fields.Add(field);
        }
    }

    /// <summary>The kind as files write it.</summary>
    public string KindName { get; }

    public ObservableCollection<FieldViewModel> Fields { get; } = new ObservableCollection<FieldViewModel>();

    public IReadOnlyList<string> Kinds
    {
        get { return _list.Kinds; }
    }

    /// <summary>The kind as it is shown, one of <see cref="Kinds"/>.</summary>
    public string? Kind
    {
        get { return DisplayNames.FromIdentifier(KindName); }
        set
        {
            string? name = _list.FindKind(value);
            if (name is not null && !string.Equals(name, KindName, StringComparison.Ordinal))
            {
                _list.ChangeKind(this, name);
            }
        }
    }

    public override bool IsNested
    {
        get { return true; }
    }

    [RelayCommand]
    public void MoveUp()
    {
        _list.Move(this, -1);
    }

    [RelayCommand]
    public void MoveDown()
    {
        _list.Move(this, 1);
    }

    [RelayCommand]
    public void Remove()
    {
        _list.Remove(this);
    }

    protected override void Show(object? value)
    {
        for (int i = 0; i < Fields.Count; i++)
        {
            Fields[i].Refresh();
        }
    }
}

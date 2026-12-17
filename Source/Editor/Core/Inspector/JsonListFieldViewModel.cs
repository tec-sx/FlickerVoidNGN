using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A JSON list of objects, such as a node's effects or conditions: a field per item, added as a copy of the last and removed one by one.</summary>
public sealed partial class JsonListFieldViewModel : FieldViewModel
{
    private readonly JsonFieldValue _list;
    private readonly FindContentFiles? _files;

    public JsonListFieldViewModel(JsonFieldValue list, FindContentFiles? files)
        : base(list)
    {
        _list = list;
        _files = files;
    }

    public ObservableCollection<FieldViewModel> Items { get; } = new ObservableCollection<FieldViewModel>();

    public override bool IsNested
    {
        get { return true; }
    }

    /// <summary>Adds an item at the end, a copy of the last one, or an empty object when the list is empty.</summary>
    [RelayCommand]
    public void Add()
    {
        if (IsReadOnly)
        {
            return;
        }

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
        _list.Set(items);
        Refresh();
    }

    [RelayCommand]
    public void Remove(FieldViewModel? item)
    {
        if (item is null || IsReadOnly)
        {
            return;
        }

        int index = Items.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        JsonArray items = ReadCopy();
        items.RemoveAt(index);
        _list.Set(items);
        Refresh();
    }

    /// <summary>Makes a field per item when the items or their kinds change, else shows each item's values.</summary>
    protected override void Show(object? value)
    {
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
            FieldViewModel field = FieldFactory.Create(values[index], _files);
            Items.Add(field);
        }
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
}

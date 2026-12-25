using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Reading;

/// <summary>
/// Which fields of a file, or of a kind's rows, were asked for while they were read, so those nobody asked for, such as a misspelled
/// name, can be told. A name that starts with <c>$</c> is a note to people and is let be. Each value is known by where it starts in
/// its row's text.
/// </summary>
public sealed class AskedFields
{
    private const long OpenedBit = 1;
    private const long RefusedPlace = -1;

    /// <summary>How many problems the file's list held before it was read; one more, and its reading may have been cut short.</summary>
    public int ProblemsBefore;

    /// <summary>What is told each field asked for by its kind of value, for tools; null while files are read.</summary>
    internal RuleForm? Form;

    private readonly HashSet<long> _asked = new HashSet<long>();
    private JsonElement[] _rows;

    public AskedFields(JsonElement root)
    {
        _rows = new JsonElement[] { root };
    }

    /// <summary>Begins anew on the rows, which it reads from as long as they are read.</summary>
    public void Begin(JsonElement[] rows)
    {
        _rows = rows;
        _asked.Clear();
    }

    /// <summary>The value was asked for, by the name of its field.</summary>
    public void Add(int row, JsonElement value)
    {
        _asked.Add(KeyOf(row, value));
    }

    /// <summary>The object was asked for a field it does not have, so it is one whose fields are read by name.</summary>
    public void Open(int row, JsonElement data)
    {
        _asked.Add(KeyOf(row, data) | OpenedBit);
    }

    /// <summary>The row was told as wrong and left half read, so nothing more is told of it.</summary>
    public void Refuse(int row)
    {
        _asked.Add(KeyOf(row, RefusedPlace));
    }

    /// <summary>Asks for every field the generated JSON code reads into the type, and into what its fields hold.</summary>
    public void Add(int row, JsonElement data, JsonTypeInfo type)
    {
        if (type.Kind == JsonTypeInfoKind.Object && data.ValueKind == JsonValueKind.Object)
        {
            Open(row, data);
            for (int i = 0; i < type.Properties.Count; i++)
            {
                JsonPropertyInfo property = type.Properties[i];
                JsonElement value;
                if (!data.TryGetProperty(property.Name, out value))
                {
                    continue;
                }

                Add(row, value);
                if (property.CustomConverter is null)
                {
                    AddHeld(row, value, property.PropertyType, type);
                }
            }
        }
        else if (type.Kind == JsonTypeInfoKind.Enumerable && data.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in data.EnumerateArray())
            {
                AddHeld(row, item, type.ElementType!, type);
            }
        }
        else if (type.Kind == JsonTypeInfoKind.Dictionary && data.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty entry in data.EnumerateObject())
            {
                AddHeld(row, entry.Value, type.ElementType!, type);
            }
        }
    }

    /// <summary>Adds the fields of the row nobody asked for, each with the way to it (<c>layers[2].fadein</c>).</summary>
    public void FindUnread(int row, List<string> into)
    {
        if (!_asked.Contains(KeyOf(row, RefusedPlace)))
        {
            Find(row, _rows[row], string.Empty, into);
        }
    }

    private void AddHeld(int row, JsonElement value, Type held, JsonTypeInfo type)
    {
        JsonTypeInfo? info;
        if ((value.ValueKind == JsonValueKind.Object || value.ValueKind == JsonValueKind.Array) && type.Options.TryGetTypeInfo(held, out info))
        {
            Add(row, value, info);
        }
    }

    // An object is read by name when it was asked for any field; one handed whole to a reader of its own is only looked into.
    private void Find(int row, JsonElement data, string way, List<string> into)
    {
        if (data.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (JsonElement item in data.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object && item.ValueKind != JsonValueKind.Array)
                {
                    return;
                }

                Find(row, item, way + "[" + index + "]", into);
                index++;
            }

            return;
        }

        if (data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        bool byName = IsReadByName(row, data);
        foreach (JsonProperty property in data.EnumerateObject())
        {
            string name = property.Name;
            if (way.Length > 0)
            {
                name = way + "." + name;
            }

            if (!byName || _asked.Contains(KeyOf(row, property.Value)))
            {
                Find(row, property.Value, name, into);
            }
            else if (!property.Name.StartsWith('$'))
            {
                into.Add(name);
            }
        }
    }

    private bool IsReadByName(int row, JsonElement data)
    {
        if (_asked.Contains(KeyOf(row, data) | OpenedBit))
        {
            return true;
        }

        foreach (JsonProperty property in data.EnumerateObject())
        {
            if (_asked.Contains(KeyOf(row, property.Value)))
            {
                return true;
            }
        }

        return false;
    }

    private long KeyOf(int row, JsonElement value)
    {
        ReadOnlySpan<byte> whole = JsonMarshal.GetRawUtf8Value(_rows[row]);
        ReadOnlySpan<byte> part = JsonMarshal.GetRawUtf8Value(value);
        int place;
        whole.Overlaps(part, out place);
        return KeyOf(row, place);
    }

    private static long KeyOf(int row, long place)
    {
        return ((long)row << 33) | ((place + 1) << 1);
    }
}

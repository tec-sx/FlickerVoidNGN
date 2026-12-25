using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Editor.Persistence.Json;

/// <summary>Finds which row of a list each row of its new version was.</summary>
internal static class JsonRows
{
    private const int None = -1;

    /// <summary>The most changed rows of a list that are looked for by their values.</summary>
    private const int MostSearched = 256;

    /// <summary>
    /// The rows the list has now, each with the one it was: the same ones at both ends, between them those of the same id or name, then
    /// those of the same value, and the rest in turn when none came or went, unless their ids tell them apart.
    /// </summary>
    public static List<JsonSlot> Match(List<JsonElement> before, JsonElement after)
    {
        List<JsonElement> rows = new List<JsonElement>(after.EnumerateArray());
        int[] olds = new int[rows.Count];
        Array.Fill(olds, None);
        int least = Math.Min(before.Count, rows.Count);
        int first = 0;
        while (first < least && JsonElement.DeepEquals(before[first], rows[first]))
        {
            olds[first] = first;
            first++;
        }

        int same = 0;
        while (same < least - first && JsonElement.DeepEquals(before[before.Count - 1 - same], rows[rows.Count - 1 - same]))
        {
            olds[rows.Count - 1 - same] = before.Count - 1 - same;
            same++;
        }

        int lastOld = before.Count - same;
        int last = rows.Count - same;
        Dictionary<string, int> keys = new Dictionary<string, int>(StringComparer.Ordinal);
        List<int> free = new List<int>();
        for (int i = first; i < lastOld; i++)
        {
            string? key = GetKey(before[i]);
            if (key is null || !keys.TryAdd(key, i))
            {
                free.Add(i);
            }
        }

        bool search = last - first <= MostSearched && free.Count <= MostSearched;
        for (int i = first; i < last; i++)
        {
            string? key = GetKey(rows[i]);
            int old;
            if (key is not null && keys.Remove(key, out old))
            {
                olds[i] = old;
            }
            else if (search)
            {
                int place = FindEqual(before, free, rows[i]);
                if (place != None)
                {
                    olds[i] = free[place];
                    free.RemoveAt(place);
                }
            }
        }

        free.AddRange(keys.Values);
        free.Sort();
        int next = 0;
        for (int i = first; i < last && lastOld == last; i++)
        {
            if (olds[i] == None)
            {
                int old = free[next];
                next++;
                if (!HasId(before[old]) || !HasId(rows[i]))
                {
                    olds[i] = old;
                }
            }
        }

        List<JsonSlot> slots = new List<JsonSlot>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            slots.Add(new JsonSlot(olds[i], null, rows[i]));
        }

        return slots;
    }

    private static int FindEqual(List<JsonElement> before, List<int> free, JsonElement row)
    {
        for (int i = 0; i < free.Count; i++)
        {
            if (JsonElement.DeepEquals(before[free[i]], row))
            {
                return i;
            }
        }

        return None;
    }

    /// <summary>What tells a row from the others of its list: its id, else its name; null for a row of neither.</summary>
    private static string? GetKey(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        JsonElement key;
        if (row.TryGetProperty("id"u8, out key) || row.TryGetProperty("name"u8, out key))
        {
            return key.GetRawText();
        }

        return null;
    }

    private static bool HasId(JsonElement row)
    {
        JsonElement id;
        return row.ValueKind == JsonValueKind.Object && row.TryGetProperty("id"u8, out id);
    }
}

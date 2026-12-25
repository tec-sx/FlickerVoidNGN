using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Persistence.Json;

/// <summary>
/// Brings the text of a JSON file up to date with new values and leaves the rest as it was written by hand: its comments, its lines
/// and spaces, the order of its members and its trailing commas. A comment goes with what stands on its line or on the line below it.
/// </summary>
public sealed class JsonText
{
    /// <summary>The most text a list of plain values takes on one line when it is written anew.</summary>
    private const int LongestLine = 100;

    private const int None = -1;

    /// <summary>What the text of an object or a list may start with; anything else is spared a reader that throws.</summary>
    private static ReadOnlySpan<byte> Starts => "{[/ \t\r\n"u8;

    private readonly byte[] _file;
    private readonly byte[] _lineEnd;
    private readonly ArrayBufferWriter<byte> _made;

    /// <summary>Whether what was written last is a comment that only a line end closes.</summary>
    private bool _commented;

    private JsonText(byte[] file)
    {
        _file = file;
        _made = new ArrayBufferWriter<byte>(file.Length + 256);
        _lineEnd = "\n"u8.ToArray();
        if (file.AsSpan().IndexOf("\r\n"u8) >= 0)
        {
            _lineEnd = "\r\n"u8.ToArray();
        }
    }

    /// <summary>
    /// The text of <paramref name="file"/> with the values of <paramref name="json"/>, which comes back as it is when the file can't be read
    /// as JSON, such as a picture. Where an object writes <paramref name="json"/> that says every default or leaves some out,
    /// <paramref name="rewrite"/> reads a file's text into one and writes it again: then only what the edit changed is put in the file.
    /// </summary>
    public static byte[] Update(byte[] file, byte[] json, Func<byte[], byte[]>? rewrite = null)
    {
        int start = 0;
        if (file.AsSpan().StartsWith(Encoding.UTF8.Preamble))
        {
            start = Encoding.UTF8.Preamble.Length;
        }

        if (start == file.Length || !Starts.Contains(file[start]))
        {
            return json;
        }

        try
        {
            using JsonDocument before = JsonDocument.Parse(file.AsMemory(start), JsonFiles.DocumentOptions);
            using JsonDocument after = JsonDocument.Parse(json, JsonFiles.DocumentOptions);
            if (rewrite is not null)
            {
                byte[]? kept = Change(file, before.RootElement, after.RootElement, start, rewrite);
                if (kept is not null)
                {
                    return kept;
                }
            }

            byte[] made = Write(file, before.RootElement, after.RootElement, start);
            if (Holds(made.AsMemory(start), after.RootElement))
            {
                return made;
            }
        }
        catch (JsonException)
        {
        }

        return json;
    }

    /// <summary>Writes the values into the file, over its text when it is there, whole or not at all.</summary>
    public static void Save(string file, string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        if (File.Exists(file))
        {
            byte[] text = File.ReadAllBytes(file);
            bytes = Update(text, bytes);
        }

        SafeFile.Write(file, bytes);
    }

    /// <summary>The file's text with what the edit changed; null when it would not be read as the edited values.</summary>
    private static byte[]? Change(byte[] file, JsonElement values, JsonElement after, int start, Func<byte[], byte[]> rewrite)
    {
        try
        {
            byte[] written = rewrite(file);
            using JsonDocument before = JsonDocument.Parse(written);
            byte[] changed = JsonChange.Apply(values, before.RootElement, after);
            using JsonDocument wanted = JsonDocument.Parse(changed);
            byte[] made = Write(file, values, wanted.RootElement, start);
            byte[] read = rewrite(made);
            return Holds(read, after) ? made : null;
        }
        catch (Exception exception) when (exception is JsonException || exception is InvalidDataException || exception is InvalidOperationException || exception is FormatException)
        {
            return null;
        }
    }

    private static byte[] Write(byte[] file, JsonElement before, JsonElement after, int start)
    {
        JsonText text = new JsonText(file);
        text.WriteFile(before, after, start);
        return text._made.WrittenSpan.ToArray();
    }

    private static bool Holds(ReadOnlyMemory<byte> text, JsonElement values)
    {
        using JsonDocument read = JsonDocument.Parse(text, JsonFiles.DocumentOptions);
        return JsonElement.DeepEquals(read.RootElement, values);
    }

    private void WriteFile(JsonElement before, JsonElement after, int start)
    {
        int root = JsonScan.SkipGap(_file, start);
        int end = JsonScan.SkipValue(_file, root);
        Copy(0, root);
        WriteValue(before, after, root, end, string.Empty);
        Copy(end, _file.Length);
    }

    /// <summary>Writes the value that stands between the places in the file as it is now; <paramref name="indent"/> is that of its line.</summary>
    private void WriteValue(JsonElement before, JsonElement after, int start, int end, string indent)
    {
        if (JsonElement.DeepEquals(before, after))
        {
            Copy(start, end);
            return;
        }

        bool holds = after.ValueKind == JsonValueKind.Object || after.ValueKind == JsonValueKind.Array;
        if (!holds || before.ValueKind != after.ValueKind)
        {
            WriteNew(after, indent, false);
            return;
        }

        List<JsonItem> items = new List<JsonItem>();
        int tail;
        int head = JsonScan.FindItems(_file, start, items, out tail);
        if (items.Count == 0 && !HasComment(start, end))
        {
            WriteNew(after, indent, false);
            return;
        }

        List<JsonElement> values = new List<JsonElement>(items.Count);
        List<JsonSlot> slots;
        if (after.ValueKind == JsonValueKind.Object)
        {
            slots = MatchMembers(before, after, values);
        }
        else
        {
            values.AddRange(before.EnumerateArray());
            slots = JsonRows.Match(values, after);
        }

        CopyLine(start, head);
        string inner = FindIndent(items, indent);
        bool lines = HasLines(items) || (items.Count == 0 && JsonScan.FindLineEnd(_file, tail, end) >= 0);
        bool trailing = items.Count > 0 && items[items.Count - 1].Comma != None;
        bool[] kept = new bool[items.Count];
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].Old != None)
            {
                kept[slots[i].Old] = true;
            }
        }

        for (int i = 0; i < slots.Count; i++)
        {
            JsonSlot slot = slots[i];
            bool comma = trailing || i < slots.Count - 1;
            if (slot.Old == None)
            {
                WriteLead(items, i, None, lines, inner);
                WriteName(slot.Name);
                bool single = IsSingle(items, slot.Value);
                WriteNew(slot.Value, inner, single);
                if (comma)
                {
                    Put(","u8);
                }

                continue;
            }

            JsonItem item = items[slot.Old];
            WriteStandalone(items, kept, slot.Old);
            WriteLead(items, i, slot.Old, lines, inner);
            Copy(item.Start, item.Value);
            WriteValue(values[slot.Old], slot.Value, item.Value, item.End, inner);
            WriteTrail(in item, comma);
        }

        WriteStandalone(items, kept, items.Count);
        bool bare = slots.Count == 0 && _made.WrittenSpan[^1] == _file[start] && !HasComment(tail, end);
        Copy(bare ? end - 1 : tail, end);
    }

    /// <summary>The members the object has now: those of the file in its order, and each new one after the one it follows in the new text.</summary>
    private static List<JsonSlot> MatchMembers(JsonElement before, JsonElement after, List<JsonElement> values)
    {
        List<JsonSlot> slots = new List<JsonSlot>();
        HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty member in before.EnumerateObject())
        {
            JsonElement value;
            if (after.TryGetProperty(member.Name, out value))
            {
                slots.Add(new JsonSlot(values.Count, member.Name, value));
                names.Add(member.Name);
            }

            values.Add(member.Value);
        }

        string? previous = null;
        foreach (JsonProperty member in after.EnumerateObject())
        {
            if (names.Add(member.Name))
            {
                int place = 0;
                while (previous is not null && slots[place].Name != previous)
                {
                    place++;
                }

                if (previous is not null)
                {
                    place++;
                }

                slots.Insert(place, new JsonSlot(None, member.Name, member.Value));
            }

            previous = member.Name;
        }

        return slots;
    }

    /// <summary>Writes what comes before an item: the file's own lines above it, or what the items have in its place when they say nothing.</summary>
    private void WriteLead(List<JsonItem> items, int place, int old, bool lines, string inner)
    {
        int from = old;
        if (from == None || !HasComment(items[from].Lead, items[from].Start))
        {
            bool moved = from == None || (from == 0) != (place == 0);
            if (moved)
            {
                from = place == 0 && items.Count > 0 && !HasComment(items[0].Lead, items[0].Start) ? 0 : None;
            }
        }

        if (from != None)
        {
            Copy(items[from].Lead, items[from].Start);
        }
        else if (lines)
        {
            PutLine(inner);
        }
        else if (place > 0)
        {
            Put(" "u8);
        }
    }

    /// <summary>Writes what follows an item on its line, with its comma or without.</summary>
    private void WriteTrail(in JsonItem item, bool comma)
    {
        if (comma == (item.Comma != None))
        {
            CopyLine(item.End, item.Trail);
        }
        else if (comma)
        {
            Put(","u8);
            CopyLine(item.End, item.Trail);
        }
        else
        {
            Copy(item.End, item.Comma);
            CopyLine(item.Comma + 1, item.Trail);
        }
    }

    /// <summary>Writes the comments that stood by themselves above the items just before <paramref name="next"/> that are gone.</summary>
    private void WriteStandalone(List<JsonItem> items, bool[] kept, int next)
    {
        int first = next;
        while (first > 0 && !kept[first - 1])
        {
            first--;
        }

        for (int i = first; i < next; i++)
        {
            int end = JsonScan.FindStandalone(_file, items[i].Lead, items[i].Start);
            Copy(items[i].Lead, end);
        }
    }

    /// <summary>Writes a value that is not in the file yet, on one line when <paramref name="single"/> asks for it.</summary>
    private void WriteNew(JsonElement value, string indent, bool single)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            WriteNewObject(value, indent, single);
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            WriteNewList(value, indent, single);
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            PutText(value.GetString()!);
        }
        else
        {
            byte[] text = Encoding.UTF8.GetBytes(value.GetRawText());
            Put(text);
        }
    }

    private void WriteNewObject(JsonElement value, string indent, bool single)
    {
        string inner = indent + "  ";
        bool empty = true;
        Put("{"u8);
        foreach (JsonProperty member in value.EnumerateObject())
        {
            WriteBreak(empty, single, inner);
            WriteName(member.Name);
            WriteNew(member.Value, inner, single);
            empty = false;
        }

        if (!empty && single)
        {
            Put(" "u8);
        }
        else if (!empty)
        {
            PutLine(indent);
        }

        Put("}"u8);
    }

    private void WriteNewList(JsonElement value, string indent, bool single)
    {
        string inner = indent + "  ";
        bool plain = IsPlain(value);
        bool line = single || plain;
        bool empty = true;
        Put("["u8);
        foreach (JsonElement row in value.EnumerateArray())
        {
            if (!plain || !empty)
            {
                WriteBreak(empty, line, inner);
            }

            WriteNew(row, inner, single);
            empty = false;
        }

        if (!empty && !line)
        {
            PutLine(indent);
        }
        else if (!empty && !plain)
        {
            Put(" "u8);
        }

        Put("]"u8);
    }

    private void WriteBreak(bool first, bool single, string inner)
    {
        if (!first)
        {
            Put(","u8);
        }

        if (single)
        {
            Put(" "u8);
        }
        else
        {
            PutLine(inner);
        }
    }

    private void WriteName(string? name)
    {
        if (name is not null)
        {
            PutText(name);
            Put(": "u8);
        }
    }

    /// <summary>Whether a list holds values only, few enough to be read on one line.</summary>
    private static bool IsPlain(JsonElement list)
    {
        int length = 0;
        foreach (JsonElement row in list.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object || row.ValueKind == JsonValueKind.Array)
            {
                return false;
            }

            length += row.GetRawText().Length + 2;
        }

        return length <= LongestLine;
    }

    /// <summary>Whether the first item of the new one's kind, an object or a list, stands on one line.</summary>
    private bool IsSingle(List<JsonItem> items, JsonElement value)
    {
        byte open = value.ValueKind == JsonValueKind.Object ? (byte)'{' : (byte)'[';
        for (int i = 0; i < items.Count; i++)
        {
            int length = items[i].End - items[i].Value;
            if (_file[items[i].Value] == open && length > 2)
            {
                return _file.AsSpan(items[i].Value, length).IndexOf((byte)'\n') < 0;
            }
        }

        return false;
    }

    private bool HasComment(int start, int end)
    {
        return _file.AsSpan(start, end - start).IndexOf((byte)'/') >= 0;
    }

    private bool HasLines(List<JsonItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (JsonScan.FindLineEnd(_file, items[i].Lead, items[i].Start) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The spaces the first item on a line of its own has before it, else two more than the line of its bracket.</summary>
    private string FindIndent(List<JsonItem> items, string indent)
    {
        for (int i = 0; i < items.Count; i++)
        {
            ReadOnlySpan<byte> lead = _file.AsSpan(items[i].Lead, items[i].Start - items[i].Lead);
            int line = lead.LastIndexOf((byte)'\n');
            if (line >= 0)
            {
                ReadOnlySpan<byte> spaces = lead.Slice(line + 1);
                int other = spaces.IndexOfAnyExcept((byte)' ', (byte)'\t');
                if (other >= 0)
                {
                    spaces = spaces.Slice(0, other);
                }

                return Encoding.UTF8.GetString(spaces);
            }
        }

        return indent + "  ";
    }

    private void Copy(int start, int end)
    {
        ReadOnlySpan<byte> text = _file.AsSpan(start, end - start);
        Put(text);
    }

    /// <summary>Copies what stands on a line after a bracket or a value, and minds a comment that only a line end closes.</summary>
    private void CopyLine(int start, int end)
    {
        Copy(start, end);
        _commented |= JsonScan.EndsInComment(_file, start, end);
    }

    private void PutLine(string indent)
    {
        Put(_lineEnd);
        byte[] spaces = Encoding.UTF8.GetBytes(indent);
        Put(spaces);
    }

    private void PutText(string text)
    {
        JsonEncodedText encoded = JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
        Put("\""u8);
        Put(encoded.EncodedUtf8Bytes);
        Put("\""u8);
    }

    private void Put(ReadOnlySpan<byte> text)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (_commented && text[0] != '\r' && text[0] != '\n')
        {
            _made.Write(_lineEnd);
        }

        _commented = false;
        _made.Write(text);
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Texts;

/// <summary>A text the player reads, as files write it: a key, its words in the language it was written in, and a note for the translator.</summary>
public readonly struct LocalizedText
{
    public static readonly LocalizedText Empty;

    public readonly string? Note;

    private readonly string? _key;
    private readonly string? _text;

    [JsonConstructor]
    public LocalizedText(string key, string text, string? note)
    {
        _key = key;
        _text = text;
        Note = note;
    }

    /// <summary>The key translations are found by; empty for a text a file left out.</summary>
    public string Key
    {
        get
        {
            return _key ?? string.Empty;
        }
    }

    /// <summary>The words as written; empty for a text a file left out.</summary>
    public string Text
    {
        get
        {
            return _text ?? string.Empty;
        }
    }

    public bool IsEmpty
    {
        get
        {
            return Key.Length == 0 && Text.Length == 0;
        }
    }

    /// <summary>A text as files write it: <c>{ "key": "Item.Ale.Name", "text": "Ale", "note": "..." }</c>; anything else is empty.</summary>
    public static LocalizedText Read(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return Empty;
        }

        string key = ReadString(data, "key");
        string text = ReadString(data, "text");
        string? note = null;
        if (data.TryGetProperty("note", out JsonElement written) && written.ValueKind == JsonValueKind.String)
        {
            note = written.GetString();
        }

        return new LocalizedText(key, text, note);
    }

    /// <summary>Writes the text as files write it, as the value of the property or list item the writer is at.</summary>
    public void Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("key", Key);
        writer.WriteString("text", Text);
        if (Note is not null)
        {
            writer.WriteString("note", Note);
        }

        writer.WriteEndObject();
    }

    private static string ReadString(JsonElement data, string name)
    {
        if (data.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return string.Empty;
    }
}

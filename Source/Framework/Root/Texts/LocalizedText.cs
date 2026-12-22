using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Framework.Reading;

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

    /// <summary>A text as files write it: <c>{ "key": "Item.Ale.Name", "text": "Ale", "note": "..." }</c>; anything else, and a wrong key or text, throws.</summary>
    public static LocalizedText Read(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("a text is an object with a key and a text, not " + data.GetRawText() + ".");
        }

        FieldReader fields = FieldReader.ForRule(data, "text");
        LocalizedText read = Read(fields);
        fields.TellUnread();
        return read;
    }

    /// <summary>The text the reader is over, what is wrong in it told.</summary>
    public static LocalizedText Read(FieldReader fields)
    {
        if (!fields.IsObject)
        {
            return Empty;
        }

        string key = fields.Text("key"u8, string.Empty);
        string text = fields.Text("text"u8, string.Empty);
        string? note = fields.Text("note"u8);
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
}

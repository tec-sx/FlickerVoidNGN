using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Texts;

/// <summary>A text the player reads, as files write it: a key, its words in the language it was written in, and a note for the translator.</summary>
public readonly struct LocalizedText
{
    public static readonly LocalizedText Empty;

    public readonly string Key;
    public readonly string Text;
    public readonly string? Note;

    [JsonConstructor]
    public LocalizedText(string key, string text, string? note)
    {
        Key = key;
        Text = text;
        Note = note;
    }

    public bool IsEmpty
    {
        get
        {
            return string.IsNullOrEmpty(Key) && string.IsNullOrEmpty(Text);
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
        if (data.TryGetProperty("note", out JsonElement written))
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
        if (data.TryGetProperty(name, out JsonElement value))
        {
            string? text = value.GetString();
            if (text != null)
            {
                return text;
            }
        }

        return string.Empty;
    }
}

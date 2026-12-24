using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Texts;

/// <summary>
/// One language's texts by key, read from a <c>.slstrings</c> file:
/// <c>{ "culture": "pl", "texts": { "Hub.Close": { "text": "Zamknij", "source": "Close" } } }</c>.
/// </summary>
public sealed class StringTable
{
    public readonly string Culture;

    private readonly Dictionary<string, string> _texts;

    public StringTable(string culture, Dictionary<string, string> texts)
    {
        Culture = culture;
        _texts = texts;
    }

    public int Count
    {
        get
        {
            return _texts.Count;
        }
    }

    public static StringTable Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, JsonFiles.DocumentOptions);
        JsonElement root = document.RootElement;
        FieldReader fields = FieldReader.ForRule(root, "the table");
        string culture = fields.Text("culture"u8, "");
        if (culture.Length == 0)
        {
            fields.TellWhole("names no \"culture\", such as pl.");
        }

        Dictionary<string, string> texts = new Dictionary<string, string>();
        FieldReader entries = fields.Inside("texts"u8);
        if (entries.IsObject)
        {
            foreach (JsonProperty entry in entries.Data.EnumerateObject())
            {
                JsonElement text = entry.Value;
                if (text.ValueKind == JsonValueKind.Object)
                {
                    text.TryGetProperty("text", out text);
                }

                if (text.ValueKind != JsonValueKind.String)
                {
                    throw new InvalidDataException("the entry " + entry.Name + " is neither a text nor { \"text\": \"...\" }.");
                }

                texts[entry.Name] = text.GetString()!;
            }
        }

        fields.TellUnread();
        return new StringTable(culture, texts);
    }

    public bool TryGet(string key, out string text)
    {
        string? found;
        if (_texts.TryGetValue(key, out found))
        {
            text = found;
            return true;
        }

        text = string.Empty;
        return false;
    }

    /// <summary>Every key and text, for merging tables of one culture.</summary>
    public IEnumerable<KeyValuePair<string, string>> Entries
    {
        get
        {
            return _texts;
        }
    }
}

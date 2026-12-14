using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Texts;

/// <summary>
/// One language's texts by key, read from a <c>.fvstrings</c> file:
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
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        string culture = string.Empty;
        if (root.TryGetProperty("culture", out JsonElement written))
        {
            culture = written.GetString() ?? string.Empty;
        }

        Dictionary<string, string> texts = new Dictionary<string, string>();
        if (root.TryGetProperty("texts", out JsonElement entries))
        {
            foreach (JsonProperty entry in entries.EnumerateObject())
            {
                if (entry.Value.TryGetProperty("text", out JsonElement text))
                {
                    texts[entry.Name] = text.GetString() ?? string.Empty;
                }
            }
        }

        return new StringTable(culture, texts);
    }

    public bool TryGet(string key, out string text)
    {
        if (_texts.TryGetValue(key, out string? found))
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

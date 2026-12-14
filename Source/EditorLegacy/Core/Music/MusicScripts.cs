using System.Text.Json;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>Reads the tags a script asks the music for: its <c>askMusic</c> nodes and effects, wherever they are in its file.</summary>
public static class MusicScripts
{
    public const string AskType = "askMusic";

    /// <summary>The tags a flow or data file asks for (not those it lets go), each once; null when it asks for none or can't be read.</summary>
    public static MusicScriptAsks? Read(string path, ReadOnlyMemory<byte> json)
    {
        List<string> asks = [];
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            Collect(document.RootElement, asks);
        }
        catch (JsonException)
        {
            return null;
        }

        if (asks.Count == 0)
        {
            return null;
        }

        string name = Path.GetFileNameWithoutExtension(path);
        return new MusicScriptAsks(name, asks);
    }

    private static void Collect(JsonElement element, List<string> asks)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (IsAsk(element) && element.GetProperty("tag").GetString() is { Length: > 0 } tag && !asks.Contains(tag))
                {
                    asks.Add(tag);
                }

                foreach (JsonProperty property in element.EnumerateObject())
                {
                    Collect(property.Value, asks);
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Collect(item, asks);
                }

                break;
        }
    }

    /// <summary>Whether an object is an ask for a tag: of the ask type, with a tag, and not letting it go.</summary>
    private static bool IsAsk(JsonElement element)
    {
        bool ask = element.TryGetProperty("$type", out JsonElement type) && type.ValueKind == JsonValueKind.String && type.GetString() == AskType;
        bool tagged = element.TryGetProperty("tag", out JsonElement tag) && tag.ValueKind == JsonValueKind.String;
        bool releases = element.TryGetProperty("release", out JsonElement release) && release.ValueKind == JsonValueKind.True;
        return ask && tagged && !releases;
    }
}

using System.Text.Json;

namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>The layers, the kits, where each project sits and the known crossings, as <c>Layers.json</c> holds them.</summary>
public sealed class LayerMap(
    IReadOnlyDictionary<string, LayerRule> layers,
    IReadOnlyDictionary<string, IReadOnlySet<string>> kits,
    IReadOnlySet<string> testUses,
    IReadOnlyDictionary<string, ProjectPlace> places,
    IReadOnlyList<KnownCrossing> known)
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public IReadOnlyDictionary<string, LayerRule> Layers { get; } = layers;

    /// <summary>Each kit and the kits it needs.</summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> Kits { get; } = kits;

    /// <summary>The layers a test may use beside what the project it tests may use.</summary>
    public IReadOnlySet<string> TestUses { get; } = testUses;

    public IReadOnlyDictionary<string, ProjectPlace> Places { get; } = places;

    public IReadOnlyList<KnownCrossing> Known { get; } = known;

    public static LayerMap Read(string path)
    {
        string json = File.ReadAllText(path);
        return Parse(json);
    }

    public static LayerMap Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, Options);
        JsonElement root = document.RootElement;

        Dictionary<string, LayerRule> layers = [];
        foreach (JsonProperty layer in root.GetProperty("layers").EnumerateObject())
        {
            HashSet<string> uses = ReadNames(layer.Value, "uses");
            bool holdsKits = layer.Value.TryGetProperty("kits", out JsonElement flag) && flag.GetBoolean();
            layers[layer.Name] = new LayerRule(uses, holdsKits);
        }

        Dictionary<string, IReadOnlySet<string>> kits = [];
        if (root.TryGetProperty("kits", out JsonElement kitsElement))
        {
            foreach (JsonProperty kit in kitsElement.EnumerateObject())
            {
                kits[kit.Name] = ReadNames(kit.Value, "needs");
            }
        }

        HashSet<string> testUses = [];
        if (root.TryGetProperty("tests", out JsonElement tests))
        {
            testUses = ReadNames(tests, "uses");
        }

        Dictionary<string, ProjectPlace> places = [];
        foreach (JsonProperty project in root.GetProperty("projects").EnumerateObject())
        {
            string layer = project.Value.GetProperty("layer").GetString()!;
            string? kit = null;
            if (project.Value.TryGetProperty("kit", out JsonElement kitName))
            {
                kit = kitName.GetString();
            }

            places[project.Name] = new ProjectPlace(layer, kit);
        }

        List<KnownCrossing> known = [];
        if (root.TryGetProperty("known", out JsonElement crossings))
        {
            foreach (JsonElement crossing in crossings.EnumerateArray())
            {
                string from = crossing.GetProperty("from").GetString()!;
                string to = crossing.GetProperty("to").GetString()!;
                string reason = crossing.GetProperty("reason").GetString()!;
                known.Add(new KnownCrossing(from, to, reason));
            }
        }

        return new LayerMap(layers, kits, testUses, places, known);
    }

    private static HashSet<string> ReadNames(JsonElement element, string property)
    {
        HashSet<string> names = [];
        if (!element.TryGetProperty(property, out JsonElement array))
        {
            return names;
        }

        foreach (JsonElement name in array.EnumerateArray())
        {
            string value = name.GetString()!;
            names.Add(value);
        }

        return names;
    }
}

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Entity = Straylight.Editor.Game.SceneEntity;



namespace Straylight.Editor.Core.Scenes;

/// <summary>
/// A kind of entity the editor can add: a name, the components it starts with, each with its defaults, and the group it is listed
/// under in the Add menu, if any, and its icon there, named as in the shell's icon set. The entity is named uniquely in the scene,
/// because names are what the outline shows.
/// </summary>
public sealed record EntityPreset(string Name, IReadOnlyList<string> Components, string? Group = null)
{
    public static IReadOnlyList<EntityPreset> All { get; } =
    [
        new("Empty", ["transform"], "Empty") { Icon = "Empty" },
        new("Mesh", ["transform", "meshLook"], "Model") { Icon = "Model" },
        new("Point Light", ["transform", "pointLight"], "Light") { Icon = "PointLight" },
        new("Spot Light", ["transform", "spotLight"], "Light") { Icon = "SpotLight" },
        new("Volume", ["transform", "volume"], "Light") { Icon = "Grid" },
        new("Probe Volume", ["transform", "volume", "probes"], "Light") { Icon = "Grid" },
        new("Fog Volume", ["transform", "volume", "fog"], "Light") { Icon = "Mood" },
        new("Indoor Volume", ["transform", "volume", "indoor"], "Light") { Icon = "Grid" },
        new("Scene Environment", ["sceneEnvironment"], "Light") { Icon = "Mood" },
        new("Camera", ["transform", "camera"], "Camera") { Icon = "Camera" },
        new("Trigger", ["transform", "volume", "trigger"], "Gameplay") { Icon = "Trigger" },
        new("Sound Emitter", ["transform", "soundEmitter"], "Sound") { Icon = "Music" },
    ];

    public string? Icon { get; init; }

    /// <summary>The starting JSON of this preset's components, over <see cref="Defaults"/>.</summary>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>();

    /// <summary>The starting JSON of components with required properties; the rest start as <c>{}</c>.</summary>
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["meshLook"] = """{ "mesh": "" }""",
        ["pointLight"] = """{ "color": [1, 1, 1], "intensity": 4, "range": 6 }""",
        ["spotLight"] = """{ "color": [1, 1, 1], "intensity": 8, "range": 10, "innerAngle": 20, "outerAngle": 30 }""",
        ["camera"] = """{ "projection": "perspective", "fieldOfView": 50, "near": 0.1, "far": 200 }""",
        ["volume"] = """{ "shape": "box", "size": [4, 3, 4] }""",
        ["probes"] = """{ "counts": [3, 2, 3] }""",
        ["fog"] = """{ "density": 0.2 }""",
    };

    /// <summary>A mesh entity named after a model file in the content folder, which it draws.</summary>
    public static EntityPreset ForModel(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText mesh = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["meshLook"] = $$"""{ "mesh": "{{mesh}}" }""" };
        return new EntityPreset(name, ["transform", "meshLook"], "Model") { Values = values, Icon = "Model" };
    }

    /// <summary>The scene entry of a new entity at <paramref name="position"/>, named apart from the <paramref name="entities"/>.</summary>
    public JsonObject Create(IEnumerable<Entity> entities, Vector3 position)
    {
        HashSet<string> taken = [];
        foreach (Entity entity in entities)
        {
            taken.Add(entity.Name);
        }

        string unique = Name;
        for (int number = 2; taken.Contains(unique); number++)
        {
            unique = $"{Name} {number}";
        }

        JsonObject entry = new() { ["name"] = unique };
        foreach (string component in Components)
        {
            string? json = Values.GetValueOrDefault(component) ?? Defaults.GetValueOrDefault(component, "{}");
            if (component == "transform")
            {
                json = string.Create(CultureInfo.InvariantCulture, $$"""{ "position": [{{position.X}}, {{position.Y}}, {{position.Z}}] }""");
            }

            entry[component] = JsonNode.Parse(json);
        }

        return entry;
    }

    /// <summary>The starting JSON of a component added in the inspector: what a preset starts it with, or an empty object.</summary>
    /// <summary>
    /// The component a new one of the kind needs beside it, added empty with it: an animator's model is drawn by a mesh look with
    /// no mesh of its own; null for none.
    /// </summary>
    public static string? GetCompanion(string component)
    {
        if (component == "animator")
        {
            return "meshLook";
        }

        return null;
    }

    public static JsonNode CreateComponent(string component)
    {
        string json = Defaults.GetValueOrDefault(component, "{}");
        return JsonNode.Parse(json)!;
    }

    public override string ToString() => Name;
}

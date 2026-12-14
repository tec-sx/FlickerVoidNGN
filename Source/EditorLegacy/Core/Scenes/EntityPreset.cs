using System.Globalization;
using System.Numerics;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Runtime.Components;

using EntityData = FlickerVoid.EngineLegacy.Runtime.Scenes.EntityData;

namespace FlickerVoid.EditorLegacy.Core.Scenes;

/// <summary>
/// A kind of entity the editor can add: a name, the components it starts with, each with its defaults, and the group it is listed
/// under in the Add menu, if any, and its icon there, named as in the shell's icon set. The entity is named uniquely in the scene,
/// because changes to the scene file match entities by name.
/// </summary>
public sealed record EntityPreset(string Name, IReadOnlyList<string> Components, string? Group = null)
{
    /// <summary>
    /// A music area: a box of a room's size standing on the ground, asking the music for nothing yet; added from the viewport's music
    /// tools, not the Add menu, as only a game with cameras and audio knows its components.
    /// </summary>
    public static EntityPreset MusicArea { get; } = new("Music Area", ["transform", "triggerArea", "musicArea"], "Sound")
    {
        Icon = "Music",
        Values = new Dictionary<string, string> { ["triggerArea"] = """{ "size": [8, 3, 8], "offset": [0, 1.5, 0] }""" },
    };

    public static IReadOnlyList<EntityPreset> All { get; } =
    [
        new("Empty", ["transform"], "Empty") { Icon = "Empty" },
        new("Mesh", ["transform", "meshRenderer"], "Model") { Icon = "Model" },
        Greybox("Box", "[1, 1, 1]"),
        Greybox("Wall", "[4, 3, 0.2]"),
        Greybox("Floor", "[4, 0.2, 4]"),
        new("Doorway", ["transform", "doorway"], "Greybox") { Icon = "Empty" },
        new("Point Light", ["transform", "pointLight"], "Light") { Icon = "PointLight" },
        new("Spot Light", ["transform", "spotLight"], "Light") { Icon = "SpotLight" },
        new("Irradiance Volume", ["transform", "irradianceVolume"], "Light") { Icon = "Grid" },
        new("Scene Mood", ["transform", "sceneMood"], "Light") { Icon = "Mood" },
        new("Scene Environment", ["transform", "sceneEnvironment"], "Light") { Icon = "Mood" },
        new("Camera", ["transform", "camera"], "Camera") { Icon = "Camera" },
    ];

    public string? Icon { get; init; }

    /// <summary>The starting JSON of this preset's components, over <see cref="Defaults"/>.</summary>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>();

    /// <summary>The starting JSON of components with required properties; the rest start as <c>{}</c>.</summary>
    private static readonly Dictionary<string, string> Defaults = new()
    {
        ["meshRenderer"] = """{ "mesh": "" }""",
    };

    /// <summary>A greybox of a typical size, to lay out a level before its models are made.</summary>
    private static EntityPreset Greybox(string name, string size)
    {
        Dictionary<string, string> values = new() { ["greybox"] = $$"""{ "size": {{size}} }""" };
        return new EntityPreset(name, ["transform", "greybox"], "Greybox") { Values = values, Icon = "Model" };
    }

    /// <summary>A mesh entity named after a model file in the content folder, which it draws.</summary>
    public static EntityPreset ForModel(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText mesh = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["meshRenderer"] = $$"""{ "mesh": "{{mesh}}" }""" };
        return new EntityPreset(name, ["transform", "meshRenderer"], "Model") { Values = values, Icon = "Model" };
    }

    /// <summary>A vehicle entity named after a vehicle file in the content folder, whose parts it spawns.</summary>
    public static EntityPreset ForVehicle(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText file = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["vehicle"] = $$"""{ "file": "{{file}}" }""" };
        return new EntityPreset(name, ["transform", "vehicle"]) { Values = values, Icon = "Vehicle" };
    }

    /// <summary>A prop entity named after a prop file in the content folder, whose parts it spawns.</summary>
    public static EntityPreset ForProp(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText file = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["prop"] = $$"""{ "file": "{{file}}" }""" };
        return new EntityPreset(name, ["transform", "prop"]) { Values = values, Icon = "Prop" };
    }

    /// <summary>A character entity named after a character file in the content folder, drawing its body.</summary>
    public static EntityPreset ForCharacter(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText file = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["character"] = $$"""{ "file": "{{file}}" }""" };
        return new EntityPreset(name, ["transform", "character"]) { Values = values, Icon = "Character" };
    }

    /// <summary>A building entity named after a building file in the content folder, whose parts it spawns.</summary>
    public static EntityPreset ForBuilding(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText file = JsonEncodedText.Encode(path);
        Dictionary<string, string> values = new() { ["building"] = $$"""{ "file": "{{file}}" }""" };
        return new EntityPreset(name, ["transform", "building"]) { Values = values, Icon = "Building" };
    }

    /// <summary>
    /// An entity named after a foliage file in the content folder: one plant whose parts it spawns, or, <paramref name="scattered"/>,
    /// copies of it scattered over the ground around the entity.
    /// </summary>
    public static EntityPreset ForFoliage(string path, bool scattered)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        JsonEncodedText file = JsonEncodedText.Encode(path);
        string component = "foliage";
        if (scattered)
        {
            component = "foliageScatter";
        }

        Dictionary<string, string> values = new() { [component] = $$"""{ "file": "{{file}}" }""" };
        return new EntityPreset(name, ["transform", component]) { Values = values, Icon = "Tree" };
    }

    /// <summary>The scene data of a new entity at <paramref name="position"/>, named apart from the entities in <paramref name="world"/>.</summary>
    public EntityData Create(World world, IEnumerable<Entity> entities, Vector3 position)
    {
        HashSet<string> taken = [];
        foreach (Entity entity in entities)
        {
            if (world.TryGet(entity, out EntityName name))
            {
                taken.Add(name.Value);
            }
        }

        string unique = Name;
        for (int number = 2; taken.Contains(unique); number++)
        {
            unique = $"{Name} {number}";
        }

        EntityData data = new() { Name = unique };
        foreach (string component in Components)
        {
            string? json = Values.GetValueOrDefault(component) ?? Defaults.GetValueOrDefault(component, "{}");
            if (component == "transform")
            {
                json = string.Create(CultureInfo.InvariantCulture, $$"""{ "position": [{{position.X}}, {{position.Y}}, {{position.Z}}] }""");
            }

            data.Components.Add(component, JsonDocument.Parse(json).RootElement.Clone());
        }

        return data;
    }

    public override string ToString() => Name;
}

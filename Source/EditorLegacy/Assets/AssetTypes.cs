using System.Text;
using System.Text.Json;

using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EditorLegacy.Core.Buildings;
using FlickerVoid.EngineLegacy.Buildings;
using FlickerVoid.EngineLegacy.Buildings.Serialization;
using FlickerVoid.EngineLegacy.Props;
using FlickerVoid.EngineLegacy.Props.Serialization;
using FlickerVoid.EngineLegacy.Foliage;
using FlickerVoid.EngineLegacy.Foliage.Serialization;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Vehicles;
using FlickerVoid.EngineLegacy.Vehicles.Serialization;

namespace FlickerVoid.EditorLegacy.Assets;

/// <summary>The kinds of content file the editor knows, each in one place: a new file type is one more <see cref="AssetType"/> here.</summary>
public static class AssetTypes
{
    private const string LookGroup = "Look";
    private const string FlowGroup = "Flow";
    private const string SoundGroup = "Sound";
    private const string TempoProperty = "tempo";

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    private static readonly JsonReaderOptions ReaderOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>A file of no type the editor knows.</summary>
    public static AssetType Other { get; } = new("Other", "File", "#9C9A88");

    public static AssetType Folder { get; } = new("Folder", "Folder", "#DCBC98");

    public static AssetType Scene { get; } = new("Scene", "Scene", "#A6C33F", ".fvscene")
    {
        New = new AssetNew("Scene", "New Scene", "scene", AssetNew.Json("\"entities\": []")),
    };

    /// <summary>A vehicle creation: New makes a car on four wheels.</summary>
    public static AssetType Vehicle { get; } = new("Vehicle", "Vehicle", "#D97BA6", VehicleFile.Extension)
    {
        New = new AssetNew("Vehicle", "New Vehicle", "vehicle", WriteVehicle),
        IsCreation = true,
    };

    /// <summary>A building creation: New makes a ground floor with an entrance, under a roof.</summary>
    public static AssetType Building { get; } = new("Building", "Building", "#C9A36B", BuildingFile.Extension)
    {
        New = new AssetNew("Building", "New Building", "building", WriteBuilding),
        IsCreation = true,
    };

    /// <summary>A prop: an object with no rules of its own, made of boxes; New makes one metre box.</summary>
    public static AssetType Prop { get; } = new("Prop", "Prop", "#B5A58C", PropFile.Extension)
    {
        New = new AssetNew("Prop", "New Prop", "prop", WriteProp),
        IsCreation = true,
    };

    /// <summary>A foliage creation: New makes a tree grown from a seed, which its creator can turn into a bush.</summary>
    public static AssetType Foliage { get; } = new("Foliage", "Tree", "#7FB069", FoliageFile.Extension)
    {
        New = new AssetNew("Tree", "New Tree", "foliage", WriteFoliage),
        IsCreation = true,
    };

    /// <summary>A character: New opens the New character popover, which makes a prototype to play with before it has a model.</summary>
    public static AssetType Character { get; } = new("Character", "Person", "#E8B04A", CharacterFile.Extension)
    {
        New = new AssetNew("Character", "New Character", "character", AssetNew.Json(null)),
        IsCreation = true,
    };

    /// <summary>An animation clip: a take of a model, its events, curves and compression.</summary>
    public static AssetType Clip { get; } = new("Clip", "Film", "#F0868C", ".fvclip");

    /// <summary>A blend space: clips placed on axes of parameters, blended by where the parameters are.</summary>
    public static AssetType BlendSpace { get; } = new("Blend Space", "ChartScatter", "#9A8CF0", ".fvblend");

    public static AssetType Skeleton { get; } = new("Skeleton", "Bone", "#D3E07A", ".fvskeleton");

    /// <summary>A compression preset: how closely clips keep their takes, and which clips it applies to.</summary>
    public static AssetType Compression { get; } = new("Compression", "Shrink", "#E77BD6", ".fvcompression");

    /// <summary>An animation setup: a character's states, pose graph and parameters.</summary>
    public static AssetType AnimationSetup { get; } = new("Animation", "Network", "#4FD67C", ".fvanim");

    /// <summary>A motion map: what each motion plays for the tags a character holds, edited in the setup editor's Motion map view.</summary>
    public static AssetType MotionMap { get; } = new("Motion Map", "Data", "#6FC9A4", MotionMapFile.Extension);

    public static AssetType Model { get; } = new("Model", "Model", "#4A9BBF", ".glb", ".gltf", ".fvmodel");

    public static AssetType Material { get; } = new("Material", "Materials", "#D8955A", ".fvmat")
    {
        New = new AssetNew("Material", "New Material", "material", AssetNew.Json("\"parameters\": {}")) { Group = LookGroup },
    };

    public static AssetType Texture { get; } = new("Texture", "Texture", "#C8553D", ".png", ".jpg", ".jpeg", ".tga", ".bmp", ".reb", ".dds");

    public static AssetType Mood { get; } = new("Mood", "Mood", "#E0AC2C", ".fvmood")
    {
        New = new AssetNew("Mood", "New Mood", "mood", AssetNew.Json(null)) { Group = LookGroup },
    };

    /// <summary>A place's light and air over the day, edited in the environment editor.</summary>
    public static AssetType Environment { get; } = new("Environment", "Mood", "#D9B23A", LightingEnvironment.Extension)
    {
        New = new AssetNew("Environment", "New Environment", "environment", AssetNew.Json("\"numbers\": {},\n  \"colors\": {}")) { Group = LookGroup },
    };

    /// <summary>The glass the main camera draws with: bloom, tonemapper, canvas and depth fade.</summary>
    public static AssetType Lens { get; } = new("Lens", "Camera", "#9FC7D8", CameraLens.Extension)
    {
        New = new AssetNew("Lens", "New Lens", "lens", AssetNew.Json(null)) { Group = LookGroup },
    };

    public static AssetType Canvas { get; } = new("Canvas", "Canvas", "#E8DCC0", ".fvcanvas")
    {
        New = new AssetNew("Canvas", "New Canvas", "canvas", AssetNew.Json(null)) { Group = LookGroup },
    };

    public static AssetType Shader { get; } = new("Shader", "Shader", "#B9C5CF", ".fvshader", ".hlsl", ".hlsli", ".spv");

    public static AssetType Data { get; } = new("Data", "Data", "#8FB8A0", DataAssets.AssetExtension);

    public static AssetType Table { get; } = new("Table", "Table", "#7FA6C9", DataAssets.TableExtension);

    public static AssetType Flow { get; } = new("Flow", "Flow", "#B48EC9", FlowGraph.Extension)
    {
        New = new AssetNew("Flow Graph", "New Flow", "flow", AssetNew.Json("\"nodes\": [ { \"$type\": \"start\", \"id\": \"start\" } ],\n  \"links\": []")) { Group = FlowGroup },
    };

    /// <summary>Layered music on a grid of bars, edited in the music editor.</summary>
    public static AssetType Music { get; } = new("Music", "Music", "#E58F65", MusicArrangement.Extension)
    {
        New = new AssetNew("Music", "New Music", "data", AssetNew.Json("\"tempo\": 120,\n  \"bus\": \"Music\",\n  \"layers\": []")) { Group = SoundGroup },
    };

    /// <summary>
    /// An ambience: a music file without a grid (a tempo of 0), whose layers loop and keep the hours; told from music by reading the
    /// file (<see cref="Read"/>), as both share the extension.
    /// </summary>
    public static AssetType Ambience { get; } = new("Ambience", "Wind", "#9FB98A", MusicArrangement.Extension)
    {
        New = new AssetNew("Ambience", "New Ambience", "data", AssetNew.Json("\"tempo\": 0,\n  \"bus\": \"Ambience\",\n  \"layers\": []")) { Group = SoundGroup },
    };

    /// <summary>A sound: a clip, or a few to pick from, with gain, pitch, spread and the bus it plays on.</summary>
    public static AssetType Sound { get; } = new("Sound", "Waveform", "#7FC4B8", SoundDefinition.Extension);

    /// <summary>A recorded or exported sound file, imported into Content; sounds and music cues play them.</summary>
    public static AssetType Audio { get; } = new("Audio", "Waveform", "#B8A27F", ".wav", ".ogg");

    /// <summary>The mix states of a game: what lowers and dulls which bus while the player is indoors, talking or in the hub.</summary>
    public static AssetType Mix { get; } = new("Mix", "Mixer", "#D9A66B", MixSet.Extension)
    {
        New = new AssetNew("Mix", "Mix", "data", WriteMix) { Group = SoundGroup },
    };

    public static AssetType Code { get; } = new("Code", "Code", "#6FC2B0", ".cs");

    /// <summary>The project file beside the content, which names the startup scene; only the references show it.</summary>
    public static AssetType Project { get; } = new("Project", "Logo", "#E0A458", ".fvproject");

    /// <summary>Every type a file can have, in the order the browser's filter and New menu list them.</summary>
    public static IReadOnlyList<AssetType> Files { get; } = [Other, Scene, Character, Vehicle, Building, Prop, Foliage, Clip, BlendSpace, Skeleton, Compression, AnimationSetup, MotionMap, Model, Material, Texture, Mood, Environment, Lens, Canvas, Shader, Data, Table, Flow, Music, Ambience, Sound, Audio, Mix, Code, Project];

    /// <summary>What Import offers, each kind with the extensions its importer in the content build reads.</summary>
    public static IReadOnlyList<AssetImport> Imports { get; } =
    [
        new("Model", Model, [".glb", ".gltf"]),
        new("Texture", Texture, [".png", ".jpg", ".jpeg", ".tga", ".bmp"]),
        new("Sound", Audio, [".wav", ".ogg"]),
    ];

    /// <summary>The content drawer's filter chips (rule R11, categories before long lists): everything, then six kinds of work.</summary>
    public static IReadOnlyList<AssetFilter> Filters { get; } =
    [
        new("All", []),
        new("Scenes", [Scene, Character, Vehicle, Building, Prop, Foliage], Scene.Color),
        new("Art", [Model, Material, Texture, Canvas, Shader], Model.Color),
        new("Animation", [Clip, BlendSpace, Skeleton, Compression, AnimationSetup, MotionMap], Clip.Color),
        new("Light", [Mood, Environment, Lens], Mood.Color),
        new("Sound", [Music, Ambience, Sound, Audio, Mix], Music.Color),
        new("Data", [Data, Table, Flow], Flow.Color),
        new("Code", [Code], Code.Color),
    ];

    /// <summary>
    /// Whether the file holds the settings of the file it is named after (an image's <c>.fvtexture</c>, a model's
    /// <c>.fvimport</c>), which that file's editor changes and the browser never lists.
    /// </summary>
    public static bool IsSettings(string path)
    {
        return path.EndsWith(TextureSettings.Extension, StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(ModelImportSettings.Extension, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The type of the file at the path, by its extension; <see cref="Other"/> for none the editor knows.</summary>
    public static AssetType Find(string path)
    {
        foreach (AssetType type in Files)
        {
            if (type.Marks(path))
            {
                return type;
            }
        }

        return Other;
    }

    /// <summary>The type of the file at the full path: by its extension, then, for music, by its tempo, as an ambience has none.</summary>
    public static AssetType Read(string fullPath)
    {
        AssetType type = Find(fullPath);
        if (type == Music && HasNoTempo(fullPath))
        {
            return Ambience;
        }

        return type;
    }

    /// <summary>Whether the file's object sets its tempo to 0; false when it leaves it out or can't be read.</summary>
    private static bool HasNoTempo(string fullPath)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(fullPath);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        Utf8JsonReader reader = new(bytes, ReaderOptions);
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return false;
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool isTempo = reader.ValueTextEquals(TempoProperty);
                reader.Read();
                if (isTempo)
                {
                    return reader.TokenType == JsonTokenType.Number && reader.GetDouble() == 0;
                }

                reader.Skip();
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static string WriteMix(string schemaPath)
    {
        MixSet mix = MixSet.Default();
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, mix, AudioJsonContext.Default.MixSet);
        }

        string body = Encoding.UTF8.GetString(stream.ToArray());
        string header = "{\n  \"$schema\": \"" + schemaPath + "\",\n";
        return header + body.TrimStart('{').TrimStart('\r', '\n') + "\n";
    }

    private static string WriteFoliage(string schemaPath)
    {
        FoliageFile tree = FoliageFile.Create(FoliageKind.Tree);
        tree.Schema = schemaPath;
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, tree, FoliageJsonContext.Default.FoliageFile);
        }

        byte[] written = stream.ToArray();
        return Encoding.UTF8.GetString(written) + "\n";
    }

    private static string WriteProp(string schemaPath)
    {
        PropFile prop = PropFile.Create();
        prop.Schema = schemaPath;
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, prop, PropsJsonContext.Default.PropFile);
        }

        byte[] written = stream.ToArray();
        return Encoding.UTF8.GetString(written) + "\n";
    }

    private static string WriteBuilding(string schemaPath)
    {
        BuildingFile building = BuildingFile.Create();
        BuildingTools.Rebuild(building);
        building.Schema = schemaPath;
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, building, BuildingsJsonContext.Default.BuildingFile);
        }

        byte[] written = stream.ToArray();
        return Encoding.UTF8.GetString(written) + "\n";
    }

    private static string WriteVehicle(string schemaPath)
    {
        VehicleFile vehicle = VehicleFile.Create(VehicleType.Car);
        vehicle.Schema = schemaPath;
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, vehicle, VehiclesJsonContext.Default.VehicleFile);
        }

        byte[] written = stream.ToArray();
        return Encoding.UTF8.GetString(written) + "\n";
    }
}

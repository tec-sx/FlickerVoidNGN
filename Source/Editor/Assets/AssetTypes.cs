using System.Text.Json;

using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets;

/// <summary>The kinds of content file the editor knows, each in one place: a new file type is one more <see cref="AssetType"/> here.</summary>
public static class AssetTypes
{
    private const string LookGroup = "Look";
    private const string FlowGroup = "Flow";
    private const string SoundGroup = "Sound";
    private const string TempoProperty = "tempo";


    private static readonly JsonReaderOptions ReaderOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>A file of no type the editor knows.</summary>
    public static AssetType Other { get; } = new("Other", "File", "#9C9A88");

    public static AssetType Folder { get; } = new("Folder", "Folder", "#DCBC98");

    public static AssetType Scene { get; } = new("Scene", "Scene", "#A6C33F", ".slscene")
    {
        New = new AssetNew("Scene", "New Scene", "scene", AssetNew.Json("\"entities\": []")),
    };

    /// <summary>A character: its model, skeleton, animation and feet; New opens the New character popover.</summary>
    public static AssetType Character { get; } = new("Character", "Person", "#E8B04A", ".slcharacter")
    {
        New = new AssetNew("Character", "New Character", "character", AssetNew.Json(null)),
        IsCreation = true,
    };

    /// <summary>An animation clip: a take of a model, its events, curves and compression.</summary>
    public static AssetType Clip { get; } = new("Clip", "Film", "#F0868C", ClipFile.Extension);

    /// <summary>A blend space: clips placed on axes of parameters, blended by where the parameters are.</summary>
    public static AssetType BlendSpace { get; } = new("Blend Space", "ChartScatter", "#9A8CF0", ".slblend");

    public static AssetType Skeleton { get; } = new("Skeleton", "Bone", "#D3E07A", ".slskeleton");

    /// <summary>An animation setup: a character's states, pose graph and parameters.</summary>
    public static AssetType AnimationSetup { get; } = new("Animation", "Network", "#4FD67C", ".slanim");

    /// <summary>A motion map: what each motion plays for the tags a character holds, edited in the setup editor's Motion map view.</summary>
    public static AssetType MotionMap { get; } = new("Motion Map", "Data", "#6FC9A4", ".slmotions");

    /// <summary>What a few people do together, as handing something over or leading by the arm: its roles, marks and timelines.</summary>
    public static AssetType Act { get; } = new("Act", "People", "#E39A6F", ".slact")
    {
        New = new AssetNew("Act", "New Act", "act", Acts.ActPresets.WriteNew),
        OpensNew = true,
    };

    public static AssetType Model { get; } = new("Model", "Model", "#4A9BBF", ".glb", ".gltf", ".slmodel");

    public static AssetType Material { get; } = new("Material", "Materials", "#D8955A", ".slmat")
    {
        New = new AssetNew("Material", "New Material", "material", AssetNew.Json("\"parameters\": {}")) { Group = LookGroup },
    };

    public static AssetType Texture { get; } = new("Texture", "Texture", "#C8553D", ".png", ".jpg", ".jpeg", ".tga", ".bmp", ".reb", ".dds");

    public static AssetType Mood { get; } = new("Mood", "Mood", "#E0AC2C", ".slmood")
    {
        New = new AssetNew("Mood", "New Mood", "mood", AssetNew.Json(null)) { Group = LookGroup },
    };

    /// <summary>A place's light and air over the day, edited in the environment editor.</summary>
    public static AssetType Environment { get; } = new("Environment", "Mood", "#D9B23A", ".slenv")
    {
        New = new AssetNew("Environment", "New Environment", "environment", AssetNew.Json("\"values\": {}")) { Group = LookGroup },
    };

    /// <summary>The glass the main camera draws with: bloom, tonemapper, canvas and depth fade.</summary>
    public static AssetType Lens { get; } = new("Lens", "Camera", "#9FC7D8", ".sllens")
    {
        New = new AssetNew("Lens", "New Lens", "lens", AssetNew.Json(null)) { Group = LookGroup },
    };

    /// <summary>A plant grown from a habit and a few numbers, made in the New Plant creator.</summary>
    public static AssetType Plant { get; } = new("Plant", "Sprout", "#8FBF5A", ".slfoliage")
    {
        New = new AssetNew("Plant", "New Plant", "foliage", AssetNew.Json("\"habit\": \"round\",\n  \"seed\": 1")) { Group = LookGroup },
        OpensNew = true,
    };

    /// <summary>A vehicle: its body, wheels, engine and seats, made in the vehicle creator.</summary>
    public static AssetType Vehicle { get; } = new("Vehicle", "Vehicle", "#D98A5B", ".slvehicle")
    {
        New = new AssetNew("Vehicle", "New Vehicle", "vehicle", Vehicles.VehiclePresets.WriteNew),
        OpensNew = true,
    };

    /// <summary>A prop: a thing to fill a level with, made of simple solids in the prop creator.</summary>
    public static AssetType Prop { get; } = new("Prop", "Prop", "#C9A06A", ".slprop")
    {
        New = new AssetNew("Prop", "New Prop", "prop", Props.PropPresets.WriteNew),
        OpensNew = true,
    };

    public static AssetType Shader { get; } = new("Shader", "Shader", "#B9C5CF", ".slshader", ".hlsl", ".hlsli", ".spv");

    public static AssetType Data { get; } = new("Data", "Data", "#8FB8A0", ".sldata");

    public static AssetType Flow { get; } = new("Flow", "Flow", "#B48EC9", ".slflow")
    {
        New = new AssetNew("Flow Graph", "New Flow", "flow", AssetNew.Json("\"nodes\": [ { \"id\": \"start\", \"type\": \"start\" } ],\n  \"links\": []")) { Group = FlowGroup },
    };

    /// <summary>Layered music on a grid of bars, edited in the music editor.</summary>
    public static AssetType Music { get; } = new("Music", "Music", "#E58F65", ".slmusic")
    {
        New = new AssetNew("Music", "New Music", "data", AssetNew.Json("\"tempo\": 120,\n  \"bus\": \"Music\",\n  \"layers\": []")) { Group = SoundGroup },
    };

    /// <summary>
    /// An ambience: a music file without a grid (a tempo of 0), whose layers loop and keep the hours; told from music by reading the
    /// file (<see cref="Read"/>), as both share the extension.
    /// </summary>
    public static AssetType Ambience { get; } = new("Ambience", "Wind", "#9FB98A", ".slmusic")
    {
        New = new AssetNew("Ambience", "New Ambience", "data", AssetNew.Json("\"tempo\": 0,\n  \"bus\": \"Ambience\",\n  \"layers\": []")) { Group = SoundGroup },
    };

    /// <summary>A sound: a clip, or a few to pick from, with gain, pitch, spread and the bus it plays on.</summary>
    public static AssetType Sound { get; } = new("Sound", "Waveform", "#7FC4B8", ".slsound");

    /// <summary>A recorded or exported sound file, imported into Content; sounds and music cues play them.</summary>
    public static AssetType Audio { get; } = new("Audio", "Waveform", "#B8A27F", ".wav", ".ogg");

    /// <summary>The mix states of a game: what lowers and dulls which bus while the player is indoors, talking or in the hub.</summary>
    public static AssetType Mix { get; } = new("Mix", "Mixer", "#D9A66B", ".slmix");

    public static AssetType Code { get; } = new("Code", "Code", "#6FC2B0", ".cs");

    /// <summary>The project file beside the content, which names the startup scene; only the references show it.</summary>
    public static AssetType Project { get; } = new("Project", "Logo", "#E0A458", ".slproject");

    /// <summary>Every type a file can have, in the order the browser's filter and New menu list them.</summary>
    public static IReadOnlyList<AssetType> Files { get; } = [Other, Scene, Character, Vehicle, Prop, Clip, BlendSpace, Skeleton, AnimationSetup, MotionMap, Act, Model, Material, Texture, Mood, Environment, Lens, Plant, Shader, Data, Flow, Music, Ambience, Sound, Audio, Mix, Code, Project];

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
        new("Scenes", [Scene, Character], Scene.Color),
        new("Art", [Model, Material, Texture, Plant, Vehicle, Prop, Shader], Model.Color),
        new("Animation", [Clip, BlendSpace, Skeleton, AnimationSetup, MotionMap, Act], Clip.Color),
        new("Light", [Mood, Environment, Lens], Mood.Color),
        new("Sound", [Music, Ambience, Sound, Audio, Mix], Music.Color),
        new("Data", [Data, Flow], Flow.Color),
        new("Code", [Code], Code.Color),
    ];

    /// <summary>
    /// Whether the file holds the settings of the file it is named after (an image's <c>.sltexture</c>, a model's
    /// <c>.slimport</c>), which that file's editor changes and the browser never lists.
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
}

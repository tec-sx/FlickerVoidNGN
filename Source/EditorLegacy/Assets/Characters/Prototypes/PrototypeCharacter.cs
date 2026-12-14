using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>
/// Makes a prototype character's files in a folder of its own: the character file with its settings, the generated model with its
/// takes and import settings, a clip file per take (in place, with its speed) and a blend space moving it by speed. Making it
/// again from changed settings writes the model anew and, in the other files, only what the settings make: the import settings'
/// skeleton, each clip's source, loop and speed, the blend space's examples; the rest of each file stays as it was edited.
/// </summary>
public static class PrototypeCharacter
{
    public const string MoveFile = "Move" + BlendSpaceFile.Extension;

    /// <summary>Where a character's clips go when its settings name no folder: <c>Animations/</c> and its name.</summary>
    public const string ClipsRoot = "Animations";

    private const string EngineSkeletons = "Engine/Animation/";

    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The engine's skeleton a prototype of the kind is posed on.</summary>
    public static string GetSkeleton(PrototypeKind kind) => EngineSkeletons + kind + SkeletonFile.Extension;

    /// <summary>The folder a character's clips go in when its settings name none.</summary>
    public static string GetDefaultClips(string name) => Combine(ClipsRoot, name);

    /// <summary>Makes a new character named <paramref name="name"/> in <paramref name="folder"/>, and returns its character file's path.</summary>
    public static string Create(IContentManager content, string folder, string name, CharacterPrototype settings)
    {
        if (settings.Clips.Length == 0)
        {
            settings.Clips = GetDefaultClips(name);
        }

        string home = folder.TrimEnd('/');
        string model = Combine(home, name + ".glb");
        JsonObject own = new()
        {
            [CharacterFile.FormatProperty] = CharacterFile.CurrentFormat,
            ["prototype"] = JsonSerializer.SerializeToNode(settings, AnimationJsonContext.Default.CharacterPrototype),
            ["skeleton"] = GetSkeleton(settings.Kind),
            ["parts"] = new JsonObject
            {
                [PrototypeModel.MeshName] = new JsonObject { ["kind"] = nameof(CharacterPartKind.Skin), ["mesh"] = model },
            },
        };

        string path = Combine(home, name + CharacterFile.Extension);
        WriteJson(content, path, own);
        Make(content, path);
        return path;
    }

    /// <summary>Makes the character's model, clips and blend space again from the settings in its file.</summary>
    public static void Make(IContentManager content, string path)
    {
        CharacterFiles files = new(content);
        CharacterFile character = files.Read(path);
        CharacterPrototype settings = character.Prototype ?? throw new InvalidOperationException($"{path} has no prototype settings to make it from.");
        SkeletonFile skeleton = content.Load(GetSkeleton(settings.Kind), AnimationJsonContext.Default.SkeletonFile);
        PrototypeBody body = PrototypeBody.Build(settings, skeleton);
        List<PrototypeTake> takes = [.. PrototypeGait.Make(body).Where(take => !settings.Skipped.Contains(take.Name))];
        string home = GetFolder(path);
        string name = Path.GetFileNameWithoutExtension(path);
        string model = Combine(home, name + ".glb");
        ModelImportSettings import = new() { Skeleton = GetSkeleton(settings.Kind) };
        string importPath = ModelImportSettings.GetPath(model);
        Patch(content, importPath, import, RenderingJsonContext.Default.ModelImportSettings, "skeleton");
        byte[] glb = PrototypeModel.ToGlb(body, takes);
        content.Write(model, glb);
        string clips = settings.Clips;
        if (clips.Length == 0)
        {
            clips = GetDefaultClips(name);
        }

        CreateFolders(content, clips);
        foreach (PrototypeTake take in takes)
        {
            ClipFile clip = new() { Source = model + "#" + take.Name, Loop = take.Loop };
            if (take.Speed > 0)
            {
                clip.Speed = take.Speed;
            }

            string clipPath = Combine(clips, take.Name + ClipFile.Extension);
            Patch(content, clipPath, clip, AnimationJsonContext.Default.ClipFile, "source", "loop", "speed");
        }

        BlendSpaceFile move = new() { Axes = [new BlendSpaceAxis { Name = "Speed", Measure = BlendSpaceMeasure.Speed }] };
        foreach (PrototypeTake take in takes)
        {
            if (take.Name == "Idle")
            {
                move.Examples.Add(new BlendSpaceExample { Clip = Combine(clips, take.Name + ClipFile.Extension), Position = [0] });
            }
            else if (take.Name is "Walk" or "Run")
            {
                move.Examples.Add(new BlendSpaceExample { Clip = Combine(clips, take.Name + ClipFile.Extension) });
            }
        }

        if (move.Examples.Count > 0)
        {
            string movePath = Combine(clips, MoveFile);
            Patch(content, movePath, move, AnimationJsonContext.Default.BlendSpaceFile, "examples");
        }
    }

    /// <summary>
    /// Writes the file made, or, where the file is there already, only the properties named from it into what the file says, a
    /// property the file made leaves out being taken out.
    /// </summary>
    private static void Patch<T>(IContentManager content, string path, T made, JsonTypeInfo<T> typeInfo, params string[] owned)
    {
        JsonObject fresh = JsonSerializer.SerializeToNode(made, typeInfo)?.AsObject() ?? [];
        JsonObject? kept = ReadObject(content, path);
        if (kept is null)
        {
            WriteJson(content, path, fresh);
            return;
        }

        foreach (string property in owned)
        {
            JsonNode? value = fresh[property];
            fresh.Remove(property);
            if (value is null)
            {
                kept.Remove(property);
            }
            else
            {
                kept[property] = value;
            }
        }

        WriteJson(content, path, kept);
    }

    /// <summary>The file's JSON object; null when it is not there or is not an object, so it is written anew.</summary>
    private static JsonObject? ReadObject(IContentManager content, string path)
    {
        string fullPath = content.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            string text = File.ReadAllText(fullPath);
            JsonNode? node = JsonNode.Parse(text, documentOptions: ReadOptions);
            return node as JsonObject;
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return null;
        }
    }

    private static void WriteJson(IContentManager content, string path, JsonObject json)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            json.WriteTo(writer);
        }

        content.Write(path, stream.ToArray());
    }

    // Makes each folder of the path that is not there yet, so a clips folder can be named several levels deep.
    private static void CreateFolders(IContentManager content, string path)
    {
        string made = "";
        foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            made = Combine(made, part);
            if (!Directory.Exists(content.GetFullPath(made)))
            {
                content.CreateFolder(made);
            }
        }
    }

    private static string GetFolder(string path)
    {
        int slash = path.LastIndexOf('/');
        if (slash < 0)
        {
            return "";
        }

        return path[..slash];
    }

    private static string Combine(string folder, string name)
    {
        if (folder.Length == 0)
        {
            return name;
        }

        return folder.TrimEnd('/') + "/" + name;
    }
}

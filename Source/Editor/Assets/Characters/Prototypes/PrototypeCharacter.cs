using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.Engine.Animation.BlendSpaces;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Serialization;
using FlickerVoid.Engine.Runtime.Content;

namespace FlickerVoid.Editor.Assets.Characters.Prototypes;

/// <summary>
/// Makes a prototype character's files in a folder of its own: the character file with its settings, the generated model with its
/// takes and import settings, a clip file per take (in place, with its speed) and a blend space moving it by speed. Making it
/// again from changed settings writes the model and clips anew and keeps the rest of the character file.
/// </summary>
public static class PrototypeCharacter
{
    public const string MoveFile = "Move" + BlendSpaceFile.Extension;

    /// <summary>Where a character's clips go when its settings name no folder: <c>Animations/</c> and its name.</summary>
    public const string ClipsRoot = "Animations";

    private const string EngineSkeletons = "Engine/Animation/";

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
        Write(content, ModelImportSettings.GetPath(model), import, RenderingJsonContext.Default.ModelImportSettings);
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

            Write(content, Combine(clips, take.Name + ClipFile.Extension), clip, AnimationJsonContext.Default.ClipFile);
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
            Write(content, Combine(clips, MoveFile), move, AnimationJsonContext.Default.BlendSpaceFile);
        }
    }

    private static void Write<T>(IContentManager content, string path, T value, JsonTypeInfo<T> typeInfo)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, value, typeInfo);
        }

        content.Write(path, stream.ToArray());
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.Tools.Builder.Formats;

using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Assets.Characters.Prototypes;

/// <summary>
/// Makes a prototype character's files in a folder of its own: the character file with its settings, extending its kind's
/// extension character (Biped's person, Quadruped's dog, Volant's bird) for the limbs, feet and look; the generated model with its
/// takes and import settings; a clip file per take (in place, with its speed) and a blend space moving it by speed. Making it
/// again from changed settings writes the model anew and, in the other files, only what the settings make: the import settings'
/// skeleton, each clip's source, loop and speed, the blend space's examples; the rest of each file stays as it was edited.
/// </summary>
public static class PrototypeCharacter
{
    /// <summary>The character file's extension, the Character extension's.</summary>
    public const string Extension = ".slcharacter";

    public const string MoveFile = "Move" + BlendSpaceFile.Extension;

    /// <summary>Where a character's clips go when its settings name no folder: <c>Animations/</c> and its name.</summary>
    public const string ClipsRoot = "Animations";

    private static readonly JsonDocumentOptions ReadOptions = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly JsonWriterOptions WriterOptions = new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The extension's skeleton a prototype of the kind is posed on.</summary>
    public static string GetSkeleton(PrototypeKind kind)
    {
        if (kind == PrototypeKind.Quadruped)
        {
            return "Extensions/Quadruped/Quadruped.slskeleton";
        }

        if (kind == PrototypeKind.Volant)
        {
            return "Extensions/Volant/Volant.slskeleton";
        }

        return "Extensions/Biped/Humanoid.slskeleton";
    }

    /// <summary>The extension's character a prototype of the kind extends, for its limbs, feet and look.</summary>
    public static string GetBase(PrototypeKind kind)
    {
        if (kind == PrototypeKind.Quadruped)
        {
            return "Extensions/Quadruped/Dog.slcharacter";
        }

        if (kind == PrototypeKind.Volant)
        {
            return "Extensions/Volant/Bird.slcharacter";
        }

        return "Extensions/Biped/Person.slcharacter";
    }

    /// <summary>The folder a character's clips go in when its settings name none.</summary>
    public static string GetDefaultClips(string name)
    {
        return Combine(ClipsRoot, name);
    }

    /// <summary>The kind's skeleton as the content holds it; throws <see cref="IOException"/>, <see cref="InvalidDataException"/> or <see cref="JsonException"/> when it can't be read.</summary>
    public static SkeletonFile ReadSkeleton(IContentManager content, PrototypeKind kind)
    {
        string path = GetSkeleton(kind);
        string fullPath = content.GetFullPath(path);
        using FileStream stream = File.OpenRead(fullPath);
        return SkeletonFile.Read(stream, path);
    }

    /// <summary>Makes a new character named <paramref name="name"/> in <paramref name="folder"/>, and returns its character file's path.</summary>
    public static string Create(IContentManager content, string folder, string name, CharacterPrototype settings)
    {
        if (settings.Clips.Length == 0)
        {
            settings.Clips = GetDefaultClips(name);
        }

        string home = folder.TrimEnd('/');
        string model = Combine(home, name + ".glb");
        JsonObject body = new JsonObject();
        body["kind"] = "skin";
        body["mesh"] = model;
        JsonObject parts = new JsonObject();
        parts[PrototypeModel.MeshName] = body;
        JsonObject own = new JsonObject();
        own[ActorFile.FormatProperty] = ActorFile.CurrentFormat;
        own["extends"] = GetBase(settings.Kind);
        own["prototype"] = JsonSerializer.SerializeToNode(settings, PrototypeJsonContext.Default.CharacterPrototype);
        own["skeleton"] = GetSkeleton(settings.Kind);
        own["parts"] = parts;

        string path = Combine(home, name + Extension);
        WriteJson(content, path, own);
        Make(content, path);
        return path;
    }

    /// <summary>The prototype settings in the character file; null when it has none or can't be read.</summary>
    public static CharacterPrototype? ReadSettings(IContentManager content, string path)
    {
        JsonObject? file = ReadObject(content, path);
        if (file is null)
        {
            return null;
        }

        JsonNode? prototype = file["prototype"];
        if (prototype is null)
        {
            return null;
        }

        try
        {
            return prototype.Deserialize(PrototypeJsonContext.Default.CharacterPrototype);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Makes the character's model, clips and blend space again from the settings in its file.</summary>
    public static void Make(IContentManager content, string path)
    {
        CharacterPrototype? read = ReadSettings(content, path);
        if (read is null)
        {
            throw new InvalidOperationException(path + " has no prototype settings to make it from.");
        }

        CharacterPrototype settings = read;
        SkeletonFile skeleton = ReadSkeleton(content, settings.Kind);
        PrototypeBody body = PrototypeBody.Build(settings, skeleton);
        IReadOnlyList<PrototypeTake> made = PrototypeGait.Make(body);
        List<PrototypeTake> takes = new List<PrototypeTake>();
        foreach (PrototypeTake take in made)
        {
            if (!settings.Skipped.Contains(take.Name))
            {
                takes.Add(take);
            }
        }

        string home = GetFolder(path);
        string name = Path.GetFileNameWithoutExtension(path);
        string model = Combine(home, name + ".glb");
        ModelImportSettings import = new ModelImportSettings();
        import.Skeleton = GetSkeleton(settings.Kind);
        string importPath = ModelImportSettings.GetPath(model);
        JsonObject importJson = ToObject(import, FormatsJsonContext.Default.ModelImportSettings);
        Patch(content, importPath, importJson, "skeleton");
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
            ClipFile clip = new ClipFile();
            clip.Source = model + "#" + take.Name;
            clip.Loop = take.Loop;
            if (take.Speed > 0)
            {
                clip.Speed = take.Speed;
            }

            string clipPath = Combine(clips, take.Name + ClipFile.Extension);
            JsonObject clipJson = ToObject(clip, FormatsJsonContext.Default.ClipFile);
            Patch(content, clipPath, clipJson, "source", "loop", "speed");
        }

        JsonArray examples = new JsonArray();
        foreach (PrototypeTake take in takes)
        {
            if (take.Name != "Idle" && take.Name != "Walk" && take.Name != "Run")
            {
                continue;
            }

            JsonObject example = new JsonObject();
            example["clip"] = Combine(clips, take.Name + ClipFile.Extension);
            if (take.Name == "Idle")
            {
                JsonArray position = new JsonArray();
                position.Add(0);
                example["position"] = position;
            }

            examples.Add(example);
        }

        if (examples.Count > 0)
        {
            JsonObject axis = new JsonObject();
            axis["name"] = "Speed";
            axis["measure"] = nameof(BlendSpaceMeasure.Speed);
            JsonArray axes = new JsonArray();
            axes.Add(axis);
            JsonObject move = new JsonObject();
            move["axes"] = axes;
            move["examples"] = examples;
            string movePath = Combine(clips, MoveFile);
            Patch(content, movePath, move, "examples");
        }
    }

    private static JsonObject ToObject<T>(T made, JsonTypeInfo<T> typeInfo)
    {
        JsonNode? node = JsonSerializer.SerializeToNode(made, typeInfo);
        if (node is JsonObject json)
        {
            return json;
        }

        return new JsonObject();
    }

    /// <summary>
    /// Writes the file made, or, where the file is there already, only the properties named from it into what the file says, a
    /// property the file made leaves out being taken out.
    /// </summary>
    private static void Patch(IContentManager content, string path, JsonObject fresh, params string[] owned)
    {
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
            JsonNode? node = JsonNode.Parse(text, null, ReadOptions);
            return node as JsonObject;
        }
        catch (IOException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void WriteJson(IContentManager content, string path, JsonObject json)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            json.WriteTo(writer);
        }

        byte[] bytes = stream.ToArray();
        content.Write(path, bytes);
    }

    // Makes each folder of the path that is not there yet, so a clips folder can be named several levels deep.
    private static void CreateFolders(IContentManager content, string path)
    {
        string made = "";
        foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            made = Combine(made, part);
            string fullPath = content.GetFullPath(made);
            if (!Directory.Exists(fullPath))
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

        return path.Substring(0, slash);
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

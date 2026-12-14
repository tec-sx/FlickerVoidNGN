using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

/// <summary>Builds character files in a temporary content folder holding the engine's skeletons, edited through the editor's unsaved content; deleted when disposed.</summary>
internal sealed class CharacterDocumentTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fv-character-" + Guid.NewGuid().ToString("N"));

    public CharacterDocumentTestsBuilder()
    {
        string skeletons = Path.Combine(_folder, "Engine", "Animation");
        Directory.CreateDirectory(skeletons);
        string source = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "Animation");
        foreach (string file in Directory.GetFiles(source, "*.fvskeleton"))
        {
            File.Copy(file, Path.Combine(skeletons, Path.GetFileName(file)));
        }

        Disk = new ContentManager(_folder);
        Content = new UnsavedContent(Disk);
    }

    public ContentManager Disk { get; }

    public UnsavedContent Content { get; }

    /// <summary>A humanoid on dual quaternions with up to eight weights, and a hero extending it with a coat.</summary>
    public CharacterDocumentTestsBuilder WithHumanoidAndHero()
    {
        WithFile("Characters/Humanoid.fvcharacter", """
            {
              "$format": 1,
              "skeleton": "Engine/Animation/Humanoid.fvskeleton",
              "parts": { "Body": { "kind": "Skin", "mesh": "Characters/Body.glb" } },
              "skinning": { "method": "DualQuaternion", "maxWeights": 8 }
            }
            """);
        WithFile("Characters/Hero.fvcharacter", """
            {
              "$format": 1,
              "extends": "Characters/Humanoid.fvcharacter",
              "parts": { "Coat": { "kind": "Skin", "mesh": "Characters/Coat.glb" } }
            }
            """);
        return this;
    }

    public CharacterDocumentTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>A hero's clips beside it: a walk and a run looping, and a jump in a folder of actions.</summary>
    public CharacterDocumentTestsBuilder WithHeroClips()
    {
        WithFile("Animations/Hero/Walk.fvclip", """{ "source": "Characters/Hero.glb#Walk", "loop": true }""");
        WithFile("Animations/Hero/Run.fvclip", """{ "source": "Characters/Hero.glb#Run", "loop": true }""");
        WithFile("Animations/Hero/Move.fvblend", """{ "examples": [] }""");
        WithFile("Animations/Hero/Actions/Jump.fvclip", """{ "source": "Characters/Hero.glb#Jump", "loop": false }""");
        return this;
    }

    /// <summary>A model's rig baked by an older engine: the rig's header with a version this engine does not read.</summary>
    public CharacterDocumentTestsBuilder WithOldRig(string model)
    {
        string fullPath = Path.Combine(_folder, Rig.GetPath(model));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        using FileStream stream = File.Create(fullPath);
        using BinaryWriter writer = new(stream);
        writer.Write(0x47495246u);
        writer.Write(RigFile.Version - 1);
        return this;
    }

    /// <summary>A model's baked rig beside it: its joints by name and parent, at rest where they are, posed on the skeleton named or its own.</summary>
    public CharacterDocumentTestsBuilder WithRig(string model, string[] names, int[] parents, string skeleton = "")
    {
        JointTransform[] rest = [.. names.Select(static _ => JointTransform.Identity)];
        Rig rig = new() { Names = names, Parents = parents, Rest = rest, InverseBinds = rest, Skeleton = skeleton };
        string fullPath = Path.Combine(_folder, Rig.GetPath(model));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        using FileStream stream = File.Create(fullPath);
        RigFile.Write(rig, stream);
        return this;
    }

    public CharacterDocument Open(string path) => new(Content, path);

    public CharacterToolViewModel OpenTool(string path)
    {
        CharacterDocument document = Open(path);
        return new CharacterToolViewModel(Content, document);
    }

    /// <summary>Changes the file on disk, as a person would by hand before opening it.</summary>
    public CharacterDocumentTestsBuilder Edit(string path, Action<JsonObject> change)
    {
        string fullPath = Path.Combine(_folder, path);
        string text = File.ReadAllText(fullPath);
        JsonObject json = JsonNode.Parse(text)!.AsObject();
        change(json);
        string written = json.ToJsonString();
        File.WriteAllText(fullPath, written);
        return this;
    }

    /// <summary>The file's own JSON as the editor holds it, unsaved edits included.</summary>
    public JsonObject ReadHeld(string path)
    {
        byte[] bytes = Content.Read(path);
        return JsonNode.Parse(bytes)!.AsObject();
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}

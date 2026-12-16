using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Characters.Prototypes;

namespace Straylight.Editor.Assets.Tests.Characters.Prototypes;

/// <summary>Builds a content folder holding the body extensions' skeletons where games find them, deleted when disposed.</summary>
internal sealed class PrototypeCharacterTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fv-prototype-" + Guid.NewGuid().ToString("N"));

    public PrototypeCharacterTestsBuilder()
    {
        foreach (PrototypeKind kind in Enum.GetValues<PrototypeKind>())
        {
            string skeleton = PrototypeCharacter.GetSkeleton(kind);
            string target = Path.Combine(_folder, skeleton);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Content", skeleton), target);
        }

        Content = new ContentManager(_folder);
    }

    public IContentManager Content { get; }

    public CharacterPrototype ReadSettings(string path) => PrototypeCharacter.ReadSettings(Content, path)!;

    public bool Exists(string path) => File.Exists(Content.GetFullPath(path));

    public byte[] ReadBytes(string path) => File.ReadAllBytes(Content.GetFullPath(path));

    public JsonObject ReadJson(string path) => JsonNode.Parse(File.ReadAllText(Content.GetFullPath(path)))!.AsObject();

    /// <summary>Changes the character file's own JSON as a person would by hand.</summary>
    public void Edit(string path, Action<JsonObject> edit)
    {
        JsonObject json = ReadJson(path);
        edit(json);
        string text = json.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Content.GetFullPath(path), text);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}

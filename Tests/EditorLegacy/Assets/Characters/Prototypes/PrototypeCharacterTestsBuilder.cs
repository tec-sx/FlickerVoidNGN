using System.Text.Json;
using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;

/// <summary>Builds a content folder holding the engine's skeletons where projects find them, deleted when disposed.</summary>
internal sealed class PrototypeCharacterTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fv-prototype-" + Guid.NewGuid().ToString("N"));

    public PrototypeCharacterTestsBuilder()
    {
        string skeletons = Path.Combine(_folder, "Engine", "Animation");
        Directory.CreateDirectory(skeletons);
        string source = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "Animation");
        foreach (string file in Directory.GetFiles(source, "*.fvskeleton"))
        {
            File.Copy(file, Path.Combine(skeletons, Path.GetFileName(file)));
        }

        Content = new ContentManager(_folder);
    }

    public IContentManager Content { get; }

    public CharacterFile Read(string path) => new CharacterFiles(Content).Read(path);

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

using System.Text.Json;

using Straylight.Editor.Assets.Materials;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Assets.Tests.Materials;

/// <summary>Builds materials and masters in a temporary content folder, served unsaved edits included, to edit and trace their lineage.</summary>
internal sealed class MaterialLineageTestsBuilder : IDisposable
{
    private readonly MaterialBrowserTestsBuilder _files = new();
    private UnsavedContent? _content;

    public UnsavedContent Content => _content ??= new UnsavedContent(new ContentManager(_files.Folder));

    /// <summary>The materials and masters of the content folder alone, with no built content.</summary>
    public MaterialLibrary Library => new(Content, null);

    public MaterialLineageTestsBuilder WithFile(string path, string text)
    {
        _files.WithFile(path, text);
        return this;
    }

    public static MaterialFile Material(string json)
    {
        byte[] contents = System.Text.Encoding.UTF8.GetBytes(json);
        return MaterialFiles.ReadMaterial(contents, "Test.slmat");
    }

    public MaterialFile Load(string path) => Library.ReadMaterial(path);

    /// <summary>A parameter as a shader declares it, its default given as JSON.</summary>
    public static ShaderParameter Parameter(string name, ShaderParameterType type, string defaultValue)
    {
        using JsonDocument parsed = JsonDocument.Parse(defaultValue);
        return new ShaderParameter { Name = name, Type = type, Default = parsed.RootElement.Clone() };
    }

    public MaterialDocument Open(string path) => new(Content, path);

    public string Read(string path) => File.ReadAllText(Path.Combine(_files.Folder, path));

    public void Dispose()
    {
        _files.Dispose();
    }
}

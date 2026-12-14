using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Selection;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Greyboxes;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Core.Tests.Selection;

/// <summary>Builds a world with rendering components and a picker with the game's mesh sources over a temporary content folder of baked models.</summary>
internal sealed class ScenePickerTestsBuilder : IDisposable
{
    private readonly string _contentFolder;
    private readonly Game _game;
    private ContentManager? _content;
    private ScenePicker? _picker;

    public ScenePickerTestsBuilder()
    {
        _game = new Game(NullLoggerFactory.Instance);
        _game.AddRendering();
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
    }

    public World World => _game.World;

    /// <summary>Writes a baked model named <paramref name="path"/> holding a square of the given half size facing +Z, centred on its origin.</summary>
    public ScenePickerTestsBuilder WithSquare(string path, float halfSize)
    {
        MeshVertex[] vertices =
        [
            new(new Vector3(-halfSize, -halfSize, 0), Vector3.UnitZ, Vector2.Zero),
            new(new Vector3(halfSize, -halfSize, 0), Vector3.UnitZ, Vector2.Zero),
            new(new Vector3(halfSize, halfSize, 0), Vector3.UnitZ, Vector2.Zero),
            new(new Vector3(-halfSize, halfSize, 0), Vector3.UnitZ, Vector2.Zero),
        ];
        uint[] indices = [0, 1, 2, 0, 2, 3];
        MaterialData material = new(Vector4.One, null);
        MeshPart part = new(vertices, indices, material);
        ModelData model = new([part]);
        string builtPath = Path.ChangeExtension(path, ".fvmodel");
        string fullPath = Path.Combine(_contentFolder, builtPath);
        using FileStream stream = File.Create(fullPath);
        ModelFile.Write(model, stream);
        return this;
    }

    public ScenePickerTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>Adds a source of meshes to the game's, as a module would.</summary>
    public ScenePickerTestsBuilder WithMeshSource(IMeshSource source)
    {
        MeshSources meshes = _game.Services.GetService<MeshSources>()!;
        meshes.Add(source);
        return this;
    }

    public Entity AddMesh(string mesh, Vector3 position, float scale = 1)
    {
        Transform transform = new() { Position = position, Scale = new Vector3(scale) };
        MeshRenderer renderer = new() { Mesh = mesh };
        return _game.World.Create(transform, renderer);
    }

    public Entity AddGreybox(Greybox greybox, Vector3 position)
    {
        Transform transform = new() { Position = position };
        return _game.World.Create(transform, greybox);
    }

    /// <summary>Reports a content file changed, as the content watcher would.</summary>
    public void NotifyChanged(string path)
    {
        _content!.NotifyChanged(path);
    }

    public ScenePicker Build()
    {
        _content = new ContentManager(_contentFolder);
        MeshSources meshes = _game.Services.GetService<MeshSources>()!;
        _picker = new ScenePicker(_content) { Meshes = meshes };
        return _picker;
    }

    public void Dispose()
    {
        _picker?.Dispose();
        _game.Dispose();
        Directory.Delete(_contentFolder, recursive: true);
    }
}

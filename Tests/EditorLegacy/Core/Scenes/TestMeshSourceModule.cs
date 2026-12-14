using FlickerVoid.EditorLegacy.Core.Tests.Selection;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EditorLegacy.Core.Tests.Scenes;

/// <summary>A project's game module that makes meshes of its own, as a creations module does.</summary>
internal sealed class TestMeshSourceModule : IGameModule
{
    public void Add(Game game)
    {
        MeshSources meshes = game.Services.GetService<MeshSources>()!;
        meshes.Add(new TestMeshSource());
    }
}

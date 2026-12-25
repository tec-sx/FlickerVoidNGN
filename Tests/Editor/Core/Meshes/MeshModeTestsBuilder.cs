using System;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>A scene of a unit box solid and a lamp, with the box entered in place; skips the test on a machine with no GPU.</summary>
internal sealed class MeshModeTestsBuilder : IDisposable
{
    public const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": {}, \"solid\": { \"box\": [1, 1, 1], \"material\": \"Stone\" } }";

    public const string Lamp = "{ \"id\": \"0000000000000001\", \"name\": \"Lamp\", \"transform\": { \"position\": [3, 4, 3] }, \"pointLight\": { \"intensity\": 60, \"range\": 20 } }";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorScene Scene { get; private set; } = null!;

    public MeshMode Enter()
    {
        return Enter(Block + ", " + Lamp);
    }

    public MeshMode Enter(string entities)
    {
        Scene = _scene.Open("Scenes/Yard.slscene", entities);
        Scene.ShowChanges();
        Entity block = Scene.Find("Block")!;
        string problem;
        MeshMode? mode = MeshMode.Enter(Scene, new EditorCamera(), block, out problem);
        if (mode is null)
        {
            throw new InvalidOperationException(problem);
        }

        return mode;
    }

    public Entity Find(string name)
    {
        return Scene.Find(name)!;
    }

    public void Dispose()
    {
        _scene.Dispose();
    }
}

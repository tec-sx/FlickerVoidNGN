using System;
using System.Numerics;
using Straylight.Framework.Presentation.Graphics.Lights;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Tests.Characters;

/// <summary>
/// A character's stage over a level with a lamp and a day, seen by the editor's camera from 3 m; skips the test on a machine with
/// no GPU, as the stage's game draws.
/// </summary>
internal sealed class CharacterStageTestsBuilder : IDisposable
{
    public const string LevelPath = "Scenes/Yard.slscene";

    public const string CharacterPath = "Characters/Bird.slcharacter";

    private const string Lamp = "{ \"id\": \"0000000000000002\", \"name\": \"Lamp\", \"transform\": { \"position\": [3, 4, 3] }, \"pointLight\": { \"intensity\": 60, \"range\": 20 } }";

    private const string Day = "{ \"id\": \"0000000000000003\", \"name\": \"Day\", \"sceneEnvironment\": { \"environment\": \"Environments/Yard.slenv\" } }";

    public readonly EditorCamera Camera = new EditorCamera();

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    private CharacterStage? _stage;

    public CharacterStageTestsBuilder()
    {
        Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 3);
    }

    public EditorScene Scene
    {
        get { return _scene.Scene; }
    }

    /// <summary>Opens the level, puts the character on its stage and shows it.</summary>
    public CharacterStage Build()
    {
        EditorScene scene = _scene.Open(LevelPath, Lamp + ", " + Day);
        UndoHistory history = new UndoHistory();
        _stage = new CharacterStage(scene, Camera, CharacterPath, history, Saved);
        scene.ShowChanges();
        return _stage;
    }

    /// <summary>The lights the stage's game draws.</summary>
    public LightTable Lights
    {
        get { return Scene.Game.Graphics!.Lights; }
    }

    /// <summary>The one point light the stage's game draws.</summary>
    public PointLight OnlyLight()
    {
        LightTable lights = Lights;
        ReadOnlySpan<Entity> entities = lights.Entities;
        return lights.GetPoint(entities[0]);
    }

    public void Dispose()
    {
        if (_stage is not null)
        {
            _stage.Dispose();
        }

        _scene.Dispose();
    }

    private static bool Saved()
    {
        return true;
    }
}

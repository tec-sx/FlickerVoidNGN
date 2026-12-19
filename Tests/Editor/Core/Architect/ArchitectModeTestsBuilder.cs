using System;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>A scene of one building, a 6 by 4 m room 3 m high standing at the origin, seen from above at an angle in a 640 by 480 view.</summary>
internal sealed class ArchitectModeTestsBuilder : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;

    public const string Building = "{ \"id\": \"0000000000000007\", \"name\": \"Hall\", \"transform\": {}, \"building\": { \"wall\": 0.3, \"floor\": 0.2, "
        + "\"storeys\": [ { \"height\": 3, \"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 6, \"z\": 0 }, { \"id\": 3, \"x\": 6, \"z\": 4 }, { \"id\": 4, \"x\": 0, \"z\": 4 } ], "
        + "\"walls\": [ { \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": 6, \"from\": 2, \"to\": 3, \"outside\": true }, { \"id\": 7, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true } ], "
        + "\"rooms\": [ { \"name\": \"Hall\", \"x\": 3, \"z\": 2 } ] } ] } }";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorScene Scene { get; private set; } = null!;

    public EditorCamera Camera { get; } = new EditorCamera();

    public GizmoSnap Snap { get; } = new GizmoSnap(new float[] { 0.5f }, 0.5f);

    public const string DoorPath = "Fittings/Door.slentity";

    public const string Door = "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Door\", \"fitting\": { \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\" } }, "
        + "{ \"id\": \"0000000000000002\", \"name\": \"Leaf\", \"parent\": \"0000000000000001\", \"solid\": { \"box\": [0.98, 2.08, 0.05] } } ] }";

    /// <summary>The plain door, a template of a fitting and its leaf, in the content.</summary>
    public FittingChoice WithDoor()
    {
        _scene.WithScene(DoorPath, System.IO.File.ReadAllText("/home/user/FlickerVoidNGN/Source/Extensions/Gameplay/Architect/Content/Fittings/Door.slentity"));
        FittingChoice door = new FittingChoice(DoorPath, "Door", "Fittings");
        return door;
    }

    public Entity Open()
    {
        Snap.IsOn = true;
        Scene = _scene.Open("Scenes/Hall.slscene", Building);
        Scene.ShowChanges();
        Camera.LookAt(new Vector3(3, 1, 2), 0.3f, -0.8f, 16);
        return Scene.Find("Hall")!;
    }

    public ArchitectMode Enter()
    {
        Entity hall = Open();
        string problem;
        ArchitectMode? mode = ArchitectMode.Enter(Scene, Camera, hall, Snap, out problem);
        if (mode is null)
        {
            throw new InvalidOperationException(problem);
        }

        return mode;
    }

    /// <summary>Draws one frame of the scene, as the viewport does.</summary>
    public void Render()
    {
        byte[] pixels = new byte[Scene.View.Width * Scene.View.Height * 4];
        Scene.View.Render(Camera, pixels);
    }

    public Vector2 See(Vector3 point)
    {
        return Camera.Project(point, Width, Height);
    }

    public void Dispose()
    {
        _scene.Dispose();
    }
}

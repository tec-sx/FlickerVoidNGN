using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework.Entities;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.UI.Stages;

namespace Straylight.Framework.UI.Tests.Stages;

/// <summary>
/// A game with an interface and no window, its screen 1280 by 720 showing the 1920 by 1080 layout at two thirds, and a stage of
/// <see cref="Scene"/> on layer 3: a camera, a turntable turning 90 degrees a second and a fifth of a degree a unit dragged, and a
/// crate on it. <see cref="ShowView"/> shows it in a view 600 by 300 units at 300, 150, so 400 by 200 pixels at 200, 100.
/// </summary>
public sealed class StageListTestsBuilder : IDisposable
{
    public const string Path = "Stages/Crate.slscene";
    public const int Layer = 3;

    public const string Scene = """
        {
          "entities": [
            { "id": "0000000000005701", "name": "Stage Camera", "transform": { "position": [0, 1, 4] }, "camera": { } },
            { "id": "0000000000005702", "name": "Turntable", "turntable": { "speed": 90, "dragSpeed": 0.2 } },
            { "id": "0000000000005703", "name": "Crate", "parent": "0000000000005702", "transform": { "position": [0, 0.5, 0] } }
          ]
        }
        """;

    private bool _built;

    public Straylight.Framework.Elements.View View { get; private set; } = null!;

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public StageList Stages
    {
        get
        {
            return Game.UI.Stages;
        }
    }

    public StageListTestsBuilder WithFile(string path, string json)
    {
        Game.Files.Add(path, json);
        return this;
    }

    /// <summary>The game started, with its stage file, and the stage of <see cref="Path"/> made on <see cref="Layer"/>.</summary>
    public Stage Build()
    {
        Start();
        return Stages.Create(Path, new StageDescription(Layer));
    }

    /// <summary>The game started with its stage file and no stage made.</summary>
    public void Start()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Game.Files.Add(Path, Scene);
        Game.Build();
    }

    /// <summary>Shows the stage over the screen; the model says whether it is seen and how wide.</summary>
    public StagedModel ShowView(Stage stage)
    {
        StagedModel model = new StagedModel(stage, 300, 150, 600, 300, PaintColor.Clear);
        View = Game.Show(model);
        return model;
    }

    public Entity Find(Stage stage, ulong id)
    {
        return stage.Scene.Find(new EntityId(id));
    }

    /// <summary>The turntable's turn about the world's up axis, in degrees from -180 to 180.</summary>
    public float Turned(Stage stage)
    {
        Entity turntable = Find(stage, 0x5702);
        Quaternion rotation = Game.Game.Transforms.GetLocal(turntable).Rotation;
        float degrees = float.RadiansToDegrees(2 * MathF.Atan2(rotation.Y, rotation.W));
        if (degrees > 180)
        {
            degrees -= 360;
        }
        else if (degrees < -180)
        {
            degrees += 360;
        }

        return degrees;
    }

    /// <summary>Drags across the screen with the left button, a frame for each step.</summary>
    public void Drag(Vector2 from, Vector2 to)
    {
        Game.Point(from.X, from.Y);
        Game.Frame();
        Game.Press(MouseButton.Left);
        Game.Frame();
        Game.Point(to.X, to.Y);
        Game.Frame();
        Game.Release(MouseButton.Left);
        Game.Frame();
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}

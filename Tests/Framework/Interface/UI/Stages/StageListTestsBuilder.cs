using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Controls;
using Straylight.Framework.Interface.UI.Stages;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Stages;

/// <summary>
/// A game with an interface and no window, its screen 1280 by 720 showing the 1920 by 1080 layout at two thirds, and a stage of
/// <see cref="Scene"/> on layer 3: a camera, a turntable turning 90 degrees a second and a fifth of a degree a unit dragged, and a
/// crate on it. <see cref="ShowView"/> shows it in a stage view 600 by 300 units at 300, 150, so 400 by 200 pixels at 200, 100.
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

    private const string Xaml = "<Canvas " + Namespaces + ">"
        + "<ui:StageView x:Name=\"Stage\" Stage=\"{Binding Stage}\" Canvas.Left=\"300\" Canvas.Top=\"150\" Width=\"600\" Height=\"300\" />"
        + "</Canvas>";

    private const string Namespaces = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
        + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" "
        + "xmlns:ui=\"clr-namespace:Straylight.Framework.Interface.UI.Controls;assembly=Straylight.Framework.Interface.UI\"";

    private bool _built;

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

    /// <summary>Shows the stage in a stage view over the screen; the element is the view's <c>Stage</c>.</summary>
    public View ShowView(Stage stage)
    {
        StageModel model = new StageModel(stage);
        View view = Game.UI.Views.Parse(Xaml, model);
        Game.UI.Layers.Add(view, 0);
        return view;
    }

    public static StageView FindView(View view)
    {
        return UIManagerTestsBuilder.Find<StageView>(view, "Stage");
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

    public sealed class StageModel
    {
        public StageModel(Stage stage)
        {
            Stage = stage;
        }

        public Stage Stage { get; }
    }
}

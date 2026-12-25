using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.UI.Screens;

namespace Straylight.Framework.UI.Tests.Screens;

/// <summary>
/// The screens in the world of a game's interface under test, over a yard seen side on: an orthographic camera at (0, 1, 10) looking
/// down -Z and seeing 10 m from bottom to top of 1280 by 720, so a metre is 72 pixels and the world's (0, 1) is the screen's middle. A
/// terminal of 2 by 1 m, 100 units a metre, stands there facing the camera, in a case that carries it.
/// </summary>
public sealed class WorldScreensTestsBuilder : IDisposable
{
    public const string CameraId = "00000000000000c1";
    public const string CaseId = "0000000000000004";
    public const string TerminalId = "0000000000000005";

    private string _more = string.Empty;
    private float _turn;
    private string _screen = """{ "view": "Terminal.slview", "size": [2, 1], "density": 100, "pointer": true }""";

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public TerminalModel Bell { get; } = new TerminalModel();

    public WorldScreens Screens => Game.UI.Screens;

    public Entity Terminal => Game.Find(TerminalId);

    public WorldScreen Screen => Screens.Get(Terminal)!;

    /// <summary>More entities of the scene.</summary>
    public WorldScreensTestsBuilder With(string entities)
    {
        _more = ", " + entities;
        return this;
    }

    /// <summary>The case and its body stand turned about the vertical from the start.</summary>
    public WorldScreensTestsBuilder Turned(float degrees)
    {
        _turn = degrees * MathF.PI / 360;
        return this;
    }

    public WorldScreensTestsBuilder WithScreen(string screen)
    {
        _screen = screen;
        return this;
    }

    public WorldScreensTestsBuilder Build()
    {
        string turn = FormattableString.Invariant($"[0, {MathF.Sin(_turn)}, 0, {MathF.Cos(_turn)}]");
        Game.WithScene($$"""
            {
              "entities": [
                { "id": "{{CameraId}}", "name": "Side", "transform": { "position": [0, 1, 10] },
                  "camera": { "projection": "orthographic", "height": 10, "near": 0.1, "far": 50 } },
                { "id": "{{CaseId}}", "name": "Case", "transform": { "position": [0, 1, -0.25], "rotation": {{turn}} }, "rigidBody": { "shape": { "box": [1.2, 0.7, 0.4] } } },
                { "id": "{{TerminalId}}", "name": "Terminal", "parent": "{{CaseId}}", "transform": { "position": [0, 0, 0.25] }, "screen": {{_screen}} }
                {{_more}}
              ]
            }
            """);
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        Game.Game.Direction!.Show(Game.Find(CameraId));
        if (Screens.Get(Terminal) != null)
        {
            Screen.Model = Bell;
        }

        Game.Run(0.1f);
        return this;
    }

    public void Move(string id, Vector3 position, float turn = 0)
    {
        Entity entity = Game.Find(id);
        Transform local = Game.Game.Transforms.GetLocal(entity);
        local.Position = position;
        local.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 180);
        Game.Game.Transforms.SetLocal(entity, in local);
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}

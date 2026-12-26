using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.UI.Markers;

namespace Straylight.Framework.UI.Tests.Markers;

/// <summary>
/// The markers of a game's interface under test, laid out at the screen's size, 1280 by 720, over a yard seen side on: an
/// orthographic camera at (0, 1, 10) looking down -Z and seeing 10 m from bottom to top, so a metre is 72 pixels and the world's
/// (0, 1) is the screen's middle; a lantern stands at (2, 0, 0).
/// </summary>
public sealed class WorldMarkersTestsBuilder : IDisposable
{
    public const string CameraId = "00000000000000c1";
    public const string LanternId = "0000000000000003";

    private const string Scene = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Side", "transform": { "position": [0, 1, 10] },
              "camera": { "projection": "orthographic", "height": 10, "near": 0.1, "far": 50 } },
            { "id": "0000000000000003", "name": "Lantern", "transform": { "position": [2, 0, 0] } }
          ]
        }
        """;

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public Entity Lantern { get; private set; }

    public WorldMarkers Build()
    {
        Game.WithScene(Scene);
        Game.Build();
        Game.UI.LayoutSize = new Vector2(1280, 720);
        Game.Game.Direction!.Show(Game.Find(CameraId));
        Lantern = Game.Find(LanternId);
        return Game.UI.Markers;
    }

    /// <summary>Whether a view is at the pixel.</summary>
    public bool IsHit(float x, float y) => Game.UI.Screen.IsOverView(new Vector2(x, y));

    public void MoveLantern(Vector3 position)
    {
        Transform local = Game.Game.Transforms.GetLocal(Lantern);
        local.Position = position;
        Game.Game.Transforms.SetLocal(Lantern, in local);
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}

using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Interface.UI.Markers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Markers;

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

    /// <summary>A named block of 40 by 20 that takes hits, aligned as given, which says where it sits against its point.</summary>
    public View Block(string name, string horizontal, string vertical)
    {
        string xaml = "<Border xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Width=\"40\" Height=\"20\" Background=\"White\""
            + " HorizontalAlignment=\"" + horizontal + "\" VerticalAlignment=\"" + vertical + "\" />";
        View view = Game.UI.Views.Parse(xaml, new EmptyModel());
        view.Root.Name = name;
        return view;
    }

    /// <summary>The name of the innermost element hit at the pixel, or null.</summary>
    public string? HitAt(float x, float y)
    {
        object? hit = Game.UI.FindTopElement(new Vector2(x, y));
        Noesis.FrameworkElement? element = hit as Noesis.FrameworkElement;
        if (element is null)
        {
            return null;
        }

        return element.Name;
    }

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

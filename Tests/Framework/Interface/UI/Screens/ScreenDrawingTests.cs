using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Entities;
using Straylight.Framework.UI.Screens;
using Straylight.Framework.UI.Tests.Drawing;

namespace Straylight.Framework.UI.Tests.Screens;

/// <summary>A screen in the world is drawn into its own picture, with smaller ones of it, which its material shows in the scene.</summary>
public sealed class ScreenDrawingTests
{
    // A camera that sees 2 m of the world on 64 pixels, and a terminal of 1 by 1 m in its middle.
    private const string Scene = """
        {
          "entities": [
            { "id": "00000000000000c1", "name": "Side", "transform": { "position": [0, 0, 10] },
              "camera": { "projection": "orthographic", "height": 2, "near": 0.1, "far": 50 } },
            { "id": "0000000000000005", "name": "Terminal", "transform": { "position": [0, 0, 0] },
              "screen": { "view": "Terminal.slview", "size": [2, 1], "density": 100 } }
          ]
        }
        """;

    [Fact]
    public void ItShinesInTheWorldAndIsDrawnAgainOnlyWhenItLooksDifferent()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.WithScene(Scene).Build();
        Show(builder);

        builder.Run(4);

        uint[] pixels = builder.ReadView();
        uint left = At(pixels, 16, 32);
        uint right = At(pixels, 60, 44);
        uint above = At(pixels, 16, 4);
        ((int)UIPassTestsBuilder.Red(left)).Should().BeGreaterThan(150);
        ((int)UIPassTestsBuilder.Green(left)).Should().BeLessThan(100);
        ((int)UIPassTestsBuilder.Green(right)).Should().BeGreaterThan(150, "the button lies at the right bottom");
        UIPassTestsBuilder.Red(above).Should().NotBe(UIPassTestsBuilder.Red(left));
        builder.UI.Statistics.ScreensDrawn.Should().Be(0, "nothing changed since the first drawing");
        builder.UI.Statistics.Drawn.Should().Be(0, "it lies on no interface over the picture");
    }

    [Fact]
    public void ItsMaterialMayBeTheGames()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Files.Add("Paper.slmat", """{ "parent": "Engine/Rendering/Masters/Painted.slmaster", "parameters": { "tint": [0, 1, 1] } }""");
        builder.WithScene(Scene.Replace("\"density\": 100", "\"density\": 100, \"material\": \"Paper.slmat\"")).Build();
        Show(builder);

        builder.Run(4);

        ((int)UIPassTestsBuilder.Red(At(builder.ReadView(), 16, 32))).Should().BeLessThan(60, "the paper takes the red away");
    }

    [Fact]
    public void LaidItIsPaintOnWhatStandsThere()
    {
        // A white wall fills the picture, its face a little behind the middle of what is laid on it.
        const string Wall = """{ "id": "0000000000000006", "name": "Wall", "transform": { "position": [0, -2, -0.3] }, "solid": { "box": [4, 4, 0.4] } },""";
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Files.Add("Thin.slmat", """{ "parent": "Engine/Rendering/Masters/Painted.slmaster", "parameters": { "flatten": 0 } }""");
        string scene = Scene.Replace("\"density\": 100", "\"density\": 100, \"material\": \"Thin.slmat\", \"laid\": 0.4").Replace("Terminal.slview", "Stencil.slview");
        builder.WithScene(scene.Replace("\"entities\": [", "\"entities\": [ " + Wall)).Build();
        builder.Game.Direction!.Show(Find(builder, "00000000000000c1"));

        builder.Run(4);

        uint[] pixels = builder.ReadView();
        uint wall = At(pixels, 16, 4);
        uint paint = At(pixels, 16, 32);
        ((int)UIPassTestsBuilder.Red(wall)).Should().BeGreaterThan(60);
        ((int)UIPassTestsBuilder.Red(paint)).Should().BeCloseTo(UIPassTestsBuilder.Red(wall), 3, "red paint takes none of the red away, however thin it is");
        ((int)UIPassTestsBuilder.Green(paint)).Should().BeInRange(UIPassTestsBuilder.Green(wall) / 3, UIPassTestsBuilder.Green(wall) * 3 / 4, "the wall shows through it");
        At(pixels, 48, 32).Should().Be(At(pixels, 48, 4), "nothing is painted there");

        Entity entity = Find(builder, "0000000000000005");
        builder.Game.Graphics!.Meshes.Has(entity).Should().BeFalse();
        builder.Game.Components.Find("decal")!.Has(entity).Should().BeFalse("its scene's file says it is a screen");
        builder.UI.Screens.Remove(entity).Should().BeTrue();
        builder.Game.Graphics.Decals.Count.Should().Be(0);
        builder.Run(2);
    }

    [Fact]
    public void AWrongMaterialIsToldAndTakesNothingWithIt()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.WithScene("""{ "entities": [ { "id": "0000000000000005", "name": "Terminal", "transform": { "position": [0, 0, 0] } } ] }""").Build();
        Entity entity = Find(builder, "0000000000000005");
        TextureTable textures = builder.Game.Engine.Graphics!.Textures;
        int before = textures.Count;
        ScreenDescription description = new ScreenDescription("Terminal.slview", new System.Numerics.Vector2(1, 1)) { Material = "None.slmat" };

        Action adding = () => builder.UI.Screens.Add(entity, in description);

        adding.Should().Throw<Straylight.Engine.Services.Resources.ResourceException>();
        textures.Count.Should().Be(before);
        description.Material = string.Empty;
        builder.UI.Screens.Add(entity, in description);
        textures.Count.Should().Be(before + 1);
        builder.UI.Screens.Remove(entity).Should().BeTrue();
        textures.Count.Should().Be(before);
        builder.Run(2);
    }

    private static void Show(UIPassTestsBuilder builder)
    {
        builder.Game.Direction!.Show(Find(builder, "00000000000000c1"));
        builder.UI.Screens.Get(Find(builder, "0000000000000005"))!.Model = new TerminalModel();
    }

    private static Entity Find(UIPassTestsBuilder builder, string id)
    {
        EntityId.TryParse(id, out EntityId parsed);
        return builder.Game.Names.Find(parsed);
    }

    private static uint At(uint[] pixels, int x, int y) => pixels[(y * UIPassTestsBuilder.Size) + x];
}

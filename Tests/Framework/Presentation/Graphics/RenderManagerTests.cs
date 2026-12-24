using System.Numerics;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Graphics.Tests;

public sealed class RenderManagerTests : IDisposable
{
    private const int Middle = (RenderManagerTestsBuilder.Size / 2 * RenderManagerTestsBuilder.Size) + (RenderManagerTestsBuilder.Size / 2);

    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DrawsTheMainViewOffScreenWhenTheEngineHasNoWindow()
    {
        Game game = _builder.Build();
        AddFloor(game);

        _builder.Run(1);

        GpuTexture target = game.Graphics!.MainView.Target!;
        target.Description.Width.Should().Be(RenderManagerTestsBuilder.Size);
        uint[] pixels = _builder.ReadPixels(target);
        pixels[Middle].Should().NotBe(pixels[0], "the floor covers the middle and not the corner");
        game.Graphics.Statistics.Views.Should().Be(1);
    }

    [Fact]
    public void TheMainViewIsAboutTheGamesPlayerWhileItShowsThem()
    {
        Game game = _builder.Build();
        Entity ada = _builder.AddEntity(new Vector3(1, 0, 0.5f));
        Renderer renderer = game.Graphics!.MainView.Renderer;

        _builder.Run(1);
        Vector3? nobody = renderer.Focus;
        game.Player = ada;
        _builder.Run(1);
        Vector3? shown = renderer.Focus;
        game.Transforms.SetWorld(ada, new Vector3(40, 0, 0), Quaternion.Identity);
        _builder.Run(1);
        Vector3? away = renderer.Focus;
        game.Transforms.SetWorld(ada, Vector3.Zero, Quaternion.Identity);
        game.Stop();
        _builder.Run(1);

        nobody.Should().BeNull();
        shown.Should().Be(new Vector3(1, 1, 0.5f), "the middle of a person who stands there");
        away.Should().BeNull("the camera looks at something else");
        renderer.Focus.Should().BeNull("nobody plays, as in the editor");
    }

    [Fact]
    public void WhoIsCarriedIsShownWithTheLargestPartOfWhatCarriesThem()
    {
        Game game = _builder.Build();
        Entity car = _builder.AddEntity(new Vector3(0, 0, 0.5f));
        Entity ada = _builder.AddEntity(new Vector3(0.2f, 0, 0));
        Renderer renderer = game.Graphics!.MainView.Renderer;
        game.Player = ada;
        _builder.Run(1);
        float alone = renderer.FocusReach;
        string[] names = new string[] { "Wheel", "Body", "Wheel 2" };
        Vector3[] sizes = new Vector3[] { new Vector3(0.6f), new Vector3(1.8f, 1.4f, 4), new Vector3(0.6f) };
        for (int i = 0; i < names.Length; i++)
        {
            Entity part = _builder.AddEntity(new Vector3(0, 0, i));
            Mesh box = _builder.MakeBox(names[i], sizes[i], 1);
            game.Graphics.Meshes.Add(part, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
            game.Transforms.SetParent(part, car);
        }

        game.Transforms.SetParent(ada, car);
        _builder.Run(2);

        alone.Should().Be(1);
        renderer.Focus!.Value.Z.Should().BeApproximately(1.5f, 0.01f);
        renderer.FocusReach.Should().BeApproximately(sizes[1].Length() / 2, 0.05f);
    }

    [Fact]
    public void ResizesTheMainViewDrawnOffScreen()
    {
        Game game = _builder.Build();
        AddFloor(game);
        const int Wider = RenderManagerTestsBuilder.Size * 2;

        game.Graphics!.ResizeMainView(Wider, RenderManagerTestsBuilder.Size);
        _builder.Run(1);

        GpuTexture target = game.Graphics.MainView.Target!;
        target.Description.Width.Should().Be(Wider);
        target.Description.Height.Should().Be(RenderManagerTestsBuilder.Size);
        uint[] pixels = _builder.ReadPixels(target);
        int middle = (RenderManagerTestsBuilder.Size / 2 * Wider) + (Wider / 2);
        pixels[middle].Should().NotBe(pixels[0], "the floor is drawn across the wider picture");
    }

    [Fact]
    public void WhatTouchedTheWorldIsForgottenOnceTheFrameIsDrawn()
    {
        Game game = _builder.Build();
        RenderScene scene = game.Graphics!.GetScene(RenderLayers.World);
        scene.Touches.Add(Vector3.Zero, 0.2f, Vector3.UnitX);

        _builder.Run(1);

        scene.Touches.Count.Should().Be(0, "whoever still moves tells it anew each frame");
    }

    [Fact]
    public void ASaveKeepsASmallPictureOfTheMainView()
    {
        Game game = _builder.Build();
        AddFloor(game);
        _builder.Run(1);

        game.Saves.Write("Save1", SaveKindType.Manual);
        _builder.Run(1);

        SmallPicture picture = PictureSection.Find(game.Saves, "Save1")!;
        picture.Width.Should().Be(PictureSection.Height, "the view is square");
        int middle = ((PictureSection.Height / 2 * picture.Width) + (picture.Width / 2)) * 3;
        picture.Pixels.AsSpan(middle, 3).ToArray().Should().NotEqual(picture.Pixels.AsSpan(0, 3).ToArray(), "the floor covers the middle and not the corner");
        PictureSection.Find(game.Saves, "Save2").Should().BeNull();
    }

    [Fact]
    public void AViewDrawsLinearValuesUnlessMadeForAScreen()
    {
        Game game = _builder.Build();
        RenderViewDescription linear = new RenderViewDescription(RenderManagerTestsBuilder.Size, RenderManagerTestsBuilder.Size, RenderLayers.World);
        RenderViewDescription screen = linear;
        screen.Srgb = true;

        RenderView sampled = game.Graphics!.CreateView(in linear);
        RenderView shown = game.Graphics.CreateView(in screen);

        sampled.Target!.Description.Format.Should().Be(PixelFormat.Rgba8UNorm);
        shown.Target!.Description.Format.Should().Be(PixelFormat.Rgba8UNormSrgb, "the bytes are what a screen shows, as an editor copies them");
        shown.Renderer.ColorFormat.Should().Be(PixelFormat.Rgba8UNormSrgb);
    }

    [Fact]
    public void TheMainViewMadeForAScreenStaysSoWhenResized()
    {
        Game game = _builder.WithScreenMainView().Build();
        const int Wider = RenderManagerTestsBuilder.Size * 2;

        game.Graphics!.ResizeMainView(Wider, RenderManagerTestsBuilder.Size);
        _builder.Run(1);

        game.Graphics.MainView.Target!.Description.Format.Should().Be(PixelFormat.Rgba8UNormSrgb);
    }

    [Fact]
    public void TheMainViewIsDrawnAsTheSettingsSayFromTheStartAndAtEachChange()
    {
        Game game = _builder.Build();
        GraphicsSettings settings = game.Engine.Graphics!.Settings;
        Renderer renderer = game.Graphics!.MainView.Renderer;
        renderer.AntiAliasing.Should().Be((AntiAliasing)settings.AntiAliasing.Integer);

        settings.AntiAliasing.TrySet("Msaa4x").Should().BeTrue();
        settings.DepthFades.TrySet("false").Should().BeTrue();

        renderer.AntiAliasing.Should().Be(AntiAliasing.Msaa4x);
        renderer.DepthFades.Should().BeFalse();
    }

    [Fact]
    public void AViewDrawsOnlyItsOwnLayer()
    {
        Game game = _builder.Build();
        AddFloor(game);
        RenderViewDescription description = new RenderViewDescription(RenderManagerTestsBuilder.Size, RenderManagerTestsBuilder.Size, 1);
        RenderView stage = game.Graphics!.CreateView(in description);
        stage.Renderer.RayTracing = false;
        stage.Camera = RenderManagerTestsBuilder.LookingDown();

        _builder.Run(1);

        uint[] world = _builder.ReadPixels(game.Graphics.MainView.Target!);
        uint[] staged = _builder.ReadPixels(stage.Target!);
        world[Middle].Should().NotBe(world[0]);
        staged[Middle].Should().Be(staged[0], "nothing stands on the stage's layer");
        game.Graphics.Statistics.Views.Should().Be(2);
    }

    [Fact]
    public void ADisabledViewIsNotDrawnAndADestroyedOneIsGone()
    {
        Game game = _builder.Build();
        RenderViewDescription description = new RenderViewDescription(32, 32, RenderLayers.World);
        RenderView second = game.Graphics!.CreateView(in description);
        second.Enabled = false;

        _builder.Run(1);
        game.Graphics.Statistics.Views.Should().Be(1);

        game.Graphics.DestroyView(second);
        game.Graphics.Views.Length.Should().Be(0);
        _builder.Run(1);
        game.Graphics.Statistics.Views.Should().Be(1);
    }

    [Fact]
    public void ACutCountsOnceInTheScenesCutsAsTheViewIsDrawn()
    {
        Game game = _builder.Build();
        RenderView main = game.Graphics!.MainView;

        main.Cut = true;
        _builder.Run(1);
        main.Cut.Should().BeFalse();
        game.Graphics.GetScene(RenderLayers.World).Cuts.Should().Be(1);

        _builder.Run(1);
        game.Graphics.GetScene(RenderLayers.World).Cuts.Should().Be(1);
    }

    [Fact]
    public void DrawsTheOverlaysAfterTheMainView()
    {
        Game game = _builder.Build();
        CountingPass pass = new CountingPass();

        game.Graphics!.AddOverlay(pass);
        _builder.Run(2);
        game.Graphics.RemoveOverlay(pass).Should().BeTrue();
        _builder.Run(1);

        pass.Executed.Should().Be(2);
    }

    [Fact]
    public void TheFrameDrawsOnceItsStructureChanged()
    {
        Game game = _builder.Build();

        _builder.Run(1);

        FrameProfile profile = game.Frame.Profile;
        int graphics = -1;
        int end = -1;
        for (int i = 0; i < profile.Count; i++)
        {
            if (profile.GetName(i) == "Graphics")
            {
                graphics = i;
            }
            else if (profile.GetName(i) == "Frame end")
            {
                end = i;
            }
        }

        graphics.Should().BeGreaterThan(end);
        end.Should().BeGreaterThan(-1);
    }

    [Fact]
    public void AGameWithoutGraphicsHasNoRenderManagerKeepsItsLooksQuietlyAndItsLightsAsRows()
    {
        _builder.WithoutGraphics().WithScene("Scenes/Yard.slscene", """
            { "entities": [ { "id": "0000000000000001", "transform": { }, "meshLook": { "mesh": "Models/Arm.glb" },
              "pointLight": { "intensity": 2 } } ] }
            """);
        Game game = _builder.Build();

        game.Graphics.Should().BeNull();
        game.Scenes.Main!.UnknownKinds.ToArray().Should().Contain(new string[] { "meshLook" });
        _builder.CountWarnings().Should().Be(0);
        Entity lamp = game.Names.Find(new EntityId(1));
        PointLights lights = game.Lighting.GetScene(0).PointLights;
        lights.Count.Should().Be(1);

        game.Transforms.SetWorld(lamp, new Vector3(3, 2, 1), Quaternion.Identity);
        _builder.Run(1);
        new Vector3(lights.X[0], lights.Y[0], lights.Z[0]).Should().Be(new Vector3(3, 2, 1));

        game.Entities.SetActive(lamp, false);
        _builder.Run(1);
        lights.Count.Should().Be(0);
    }

    [Fact]
    public void AFrameWhosePassThrewIsEndedAndTheNextOneDraws()
    {
        Game game = _builder.Build();
        AddFloor(game);
        CountingPass pass = new CountingPass();
        game.Graphics!.AddOverlay(pass);
        game.Graphics.MainView.Renderer.Profiling = true;
        _builder.Run(2);
        pass.Throws = true;

        Action failed = () => _builder.Run(1);
        failed.Should().Throw<NotSupportedException>();
        pass.Throws = false;
        _builder.Run(3);

        pass.Executed.Should().Be(5);
    }

    private void AddFloor(Game game)
    {
        Entity floor = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Floor", new Vector3(2, 0.1f, 2), 1);
        game.Graphics!.Meshes.Add(floor, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        Entity lamp = _builder.AddEntity(new Vector3(0, 2, 0));
        PointLight light = PointLight.Default();
        light.Intensity = 20;
        game.Graphics.Lights.AddPoint(lamp, in light);
    }

    private sealed class CountingPass : IRenderPass
    {
        public int Executed;
        public bool Throws;

        public string Name
        {
            get
            {
                return "Counting";
            }
        }

        public void Prepare(RenderContext context)
        {
        }

        public void Execute(RenderContext context)
        {
            if (Throws)
            {
                // In the middle of its drawing, with its timer open.
                ColorTarget[] colors = new ColorTarget[] { new ColorTarget(context.ColorTarget, LoadAction.Load, Vector4.Zero) };
                context.Commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
                context.Commands.BeginTimer("Half");
                context.Commands.BeginRendering(colors);
                throw new NotSupportedException("The pass fails.");
            }

            Executed++;
        }

        public void Dispose()
        {
        }
    }
}

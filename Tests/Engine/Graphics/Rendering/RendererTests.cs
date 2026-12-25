using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;
    private const int Corner = 4;

    // Columns of the floor, 16 pixels a unit from x = 0 at the middle: half a unit right, where the blocker's shadow from a sun
    // slanted to +x falls, half a unit left, beside the blocker, and 0.6 right, behind it from a lamp 1 unit up at x = -0.5.
    private const int BehindBlocker = 40;
    private const int BesideBlocker = 24;
    private const int PointShadowed = 42;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ClearsTheTargetWithoutACamera()
    {
        _builder.Build();
        _builder.Scene.CameraCount = 0;

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(0xFF000000u);
    }

    [Fact]
    public void LightsAMeshTheSunShinesOn()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        uint[] sunny = _builder.Render();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        uint[] shaded = _builder.Render();

        uint lit = RendererTestsBuilder.Pixel(sunny, Middle, Middle);
        uint ambient = RendererTestsBuilder.Pixel(shaded, Middle, Middle);
        uint empty = RendererTestsBuilder.Pixel(sunny, Corner, Corner);
        RendererTestsBuilder.Red(lit).Should().BeGreaterThan(RendererTestsBuilder.Red(ambient) + 40, "the sun shines straight down on the white floor");
        RendererTestsBuilder.Red(ambient).Should().BeGreaterThan(20, "the ambient light still shows it");
        RendererTestsBuilder.Red(lit).Should().Be(RendererTestsBuilder.Green(lit), "white lit by white stays grey");
        RendererTestsBuilder.Red(empty).Should().BeLessThan(20, "nothing stands at the corners of the view");
    }

    [Fact]
    public void LightsOnlyWhatAPointLightReaches()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Ambient = 0;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        PointLight lamp = PointLight.Default();
        lamp.Color = new Vector3(1, 0.5f, 0.25f);
        lamp.Intensity = 4;
        lamp.Range = 1;
        _builder.Scene.PointLights.Add(new Vector3(0.8f, 0.3f, 0), lamp);

        uint[] pixels = _builder.Render();

        uint near = RendererTestsBuilder.Pixel(pixels, 44, Middle);
        uint far = RendererTestsBuilder.Pixel(pixels, 20, Middle);
        RendererTestsBuilder.Red(near).Should().BeGreaterThan(60, "the lamp hangs just above this side of the floor");
        RendererTestsBuilder.Red(near).Should().BeGreaterThan(RendererTestsBuilder.Blue(near), "its light is warm");
        RendererTestsBuilder.Red(far).Should().BeLessThan(10, "the lamp's light ends 1 unit from it");
        renderer.Context.LightCount.Should().Be(1);
    }

    [Fact]
    public void DrawsAPartWithItsMastersMaterial()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        MaterialHandle wood = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Wood.slmat").Handle;
        MaterialHandle[] materials = new MaterialHandle[] { wood };
        _builder.Scene.Meshes.SetMaterials(row, materials);

        uint[] pixels = _builder.Render();

        uint lit = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        renderer.Context.Draws.Master[0].Should().Be(_builder.Graphics.Materials.GetMaster(wood));
        RendererTestsBuilder.Red(lit).Should().BeGreaterThan(RendererTestsBuilder.Blue(lit) + 20, "wood is tinted brown");
    }

    [Fact]
    public void FillsWhatTheSceneLeavesEmptyWithTheSky()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();

        uint[] black = _builder.Render();
        renderer.Sky = true;
        uint[] sky = _builder.Render();

        uint top = RendererTestsBuilder.Pixel(sky, Middle, Corner);
        uint bottom = RendererTestsBuilder.Pixel(sky, Middle, RendererTestsBuilder.Size - Corner);
        RendererTestsBuilder.Pixel(black, Middle, Corner).Should().Be(0u, "the sky is off by default, leaving the background clear");
        RendererTestsBuilder.Blue(top).Should().BeGreaterThan(RendererTestsBuilder.Red(top), "the zenith is blue");
        RendererTestsBuilder.Blue(top).Should().BeGreaterThan(RendererTestsBuilder.Blue(bottom), "the ground under the horizon is darker");
    }

    [Fact]
    public void ADarkSkyShowsNoBands()
    {
        Renderer renderer = _builder.BuildSrgb();
        _builder.LookAhead();
        renderer.Sky = true;
        renderer.Mood.Tonemapper = Tonemapper.None;
        renderer.Mood.StarIntensity = 0;
        renderer.Mood.SunDiscIntensity = 0;
        renderer.Mood.SunGlow = 0;
        renderer.Mood.MoonDiscIntensity = 0;
        renderer.Mood.MoonCorona = 0;
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.SkyZenith = new Vector3(0.004f);
        renderer.Mood.SkyHorizon = new Vector3(0.006f);

        uint[] pixels = _builder.Render();

        const int Width = 16;
        int first = (RendererTestsBuilder.Size - Width) / 2;
        int mixed = 0;
        float before = 0;
        for (int row = 0; row < (RendererTestsBuilder.Size / 2) - 4; row++)
        {
            int least = 255;
            int most = 0;
            float sum = 0;
            for (int column = first; column < first + Width; column++)
            {
                uint pixel = RendererTestsBuilder.Pixel(pixels, column, row);
                int red = RendererTestsBuilder.Red(pixel);
                least = Math.Min(least, red);
                most = Math.Max(most, red);
                sum += red;
            }

            float mean = sum / Width;
            (most - least).Should().BeLessThanOrEqualTo(1, "the noise is under half a step either way");
            mean.Should().BeGreaterThan(before - 0.15f, "row {0} is no darker than the one above it", row);
            before = mean;
            if (most > least)
            {
                mixed++;
            }
        }

        mixed.Should().BeGreaterThan(20, "most rows lie between two steps and show both");
    }

    [Fact]
    public void PowerDeepensTheMiddleTonesOfTheGradedImage()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Tonemapper = Tonemapper.None;

        uint[] plain = _builder.Render();
        renderer.Mood.Power = 2;
        uint[] deep = _builder.Render();

        uint before = RendererTestsBuilder.Pixel(plain, Middle, Middle);
        uint after = RendererTestsBuilder.Pixel(deep, Middle, Middle);
        float red = RendererTestsBuilder.Red(before) / 255f;
        float expected = red * red * 255f;
        RendererTestsBuilder.Red(after).Should().BeLessThan(RendererTestsBuilder.Red(before), "a power above 1 darkens what is below white");
        ((float)RendererTestsBuilder.Red(after)).Should().BeApproximately(expected, 6, "the screen colour is raised to the power");
    }

    [Fact]
    public void SeesTheSkyThroughTheFog()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();
        renderer.Sky = true;

        uint[] clear = _builder.Render();
        renderer.Mood.FogDensity = 1;
        renderer.Mood.FogColor = new Vector3(1, 0.1f, 0.1f);
        renderer.Mood.FogRange = 20;
        uint[] foggy = _builder.Render();

        uint before = RendererTestsBuilder.Pixel(clear, Middle, Corner);
        uint after = RendererTestsBuilder.Pixel(foggy, Middle, Corner);
        RendererTestsBuilder.Blue(before).Should().BeGreaterThan(RendererTestsBuilder.Red(before), "the clear zenith is blue");
        RendererTestsBuilder.Red(after).Should().BeGreaterThan(RendererTestsBuilder.Blue(after) + 10, "thick red fog hides the blue zenith");
    }

    [Fact]
    public void ShowsTheCanvasWhereNothingIsPaintedUnlessToldToLeaveItOut()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();
        renderer.Mood.Canvas = _builder.LoadTexture("Canvas.dds", 255, 0, 0);

        uint[] shown = _builder.Render();
        renderer.Canvas = false;
        uint[] left = _builder.Render();

        RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(shown, Middle, Corner)).Should().BeGreaterThan(200, "bare canvas shows where nothing was painted");
        RendererTestsBuilder.Pixel(left, Middle, Corner).Should().Be(0u, "the editor's viewport can leave the canvas out");
    }

    [Fact]
    public void CullsMeshesOutsideTheView()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, new Vector3(100, 0, 0));
        _builder.Place(floor, 2, Vector3.Zero);

        _builder.Render();

        renderer.Context.VisibleMeshes.ToArray().Should().Equal(1);
        renderer.Context.Draws.Count.Should().Be(1);
        renderer.Context.Draws.Row[0].Should().Be(1);
    }

    [Fact]
    public void DrawsASmallMeshAtACoarserLevel()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", true);
        _builder.Place(floor, 1, Vector3.Zero);

        _builder.Render();
        int near = renderer.Context.Draws.Part[0];
        _builder.Lens = CameraProjection.Orthographic(400, 0.1f, 50);
        _builder.AddCamera();
        _builder.Render();
        int far = renderer.Context.Draws.Part[0];

        near.Should().Be(0, "the floor fills half the view");
        far.Should().Be(1, "the floor is a speck in a view 400 units across");
        renderer.Context.Draws.Count.Should().Be(1);
    }

    [Fact]
    public void KeepsWhereAMeshStoodTheFrameBefore()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 7, Vector3.Zero);

        _builder.Render();
        Matrix4x4 first = renderer.Context.PreviousWorlds[row];
        Matrix4x4 moved = Matrix4x4.CreateTranslation(0.5f, 0, 0);
        _builder.Scene.Meshes.World[row] = moved;
        _builder.Render();
        Matrix4x4 second = renderer.Context.PreviousWorlds[row];

        first.Should().Be(Matrix4x4.Identity, "the first frame has nothing before it");
        second.Should().Be(Matrix4x4.Identity, "the floor stood at the origin the frame before");
    }

    [Fact]
    public void LightsTheSameWhetherTheGpuOrTheCpuSortsTheLights()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        for (int index = 0; index < 5; index++)
        {
            PointLight lamp = PointLight.Default();
            lamp.Color = new Vector3(1, 0.3f * index, 1 - (0.2f * index));
            lamp.Intensity = 3;
            lamp.Range = 0.8f;
            Vector3 place = new Vector3(-0.8f + (0.4f * index), 0.3f, 0.5f - (0.25f * index));
            _builder.Scene.PointLights.Add(place, lamp);
        }

        uint[] gpu = _builder.Render();
        renderer.GpuLightClusters = false;
        uint[] cpu = _builder.Render();

        renderer.Context.LightClusterBuffer.Should().BeNull("the CPU sorted the lights of the last frame");
        int lit = 0;
        for (int index = 0; index < gpu.Length; index++)
        {
            int red = RendererTestsBuilder.Red(gpu[index]);
            int cpuRed = RendererTestsBuilder.Red(cpu[index]);
            int blue = RendererTestsBuilder.Blue(gpu[index]);
            int cpuBlue = RendererTestsBuilder.Blue(cpu[index]);
            red.Should().BeCloseTo(cpuRed, 1);
            blue.Should().BeCloseTo(cpuBlue, 1);
            if (red > 30)
            {
                lit++;
            }
        }

        lit.Should().BeGreaterThan(100, "the lamps light the floor");
    }

    [Fact]
    public void ShadowsWhatAMeshHidesFromTheSun()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        PlaceFloorAndBlocker();

        uint[] shadowed = _builder.Render();
        renderer.Mood.SunShadowDistance = 0;
        uint[] unshadowed = _builder.Render();

        int behind = RedAt(shadowed, BehindBlocker);
        int behindUnshadowed = RedAt(unshadowed, BehindBlocker);
        int beside = RedAt(shadowed, BesideBlocker);
        int besideUnshadowed = RedAt(unshadowed, BesideBlocker);
        behind.Should().BeLessThan(behindUnshadowed - 20, "the blocker half a unit up hides this from the slanted sun");
        beside.Should().BeCloseTo(besideUnshadowed, 2, "the sun still reaches the floor on the blocker's other side");
    }

    [Fact]
    public void KeepsTheSunsShadowWhileNothingMoves()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        int blocker = PlaceFloorAndBlocker();

        _builder.Render();
        int firstDrawn = renderer.Statistics.ShadowTilesDrawn;
        _builder.Render();
        int kept = renderer.Statistics.ShadowTilesKept;
        int keptDrawn = renderer.Statistics.ShadowTilesDrawn;
        Matrix4x4 sized = Matrix4x4.CreateScale(0.25f);
        Matrix4x4 raised = Matrix4x4.CreateTranslation(0, 0.6f, 0);
        Matrix4x4 lifted = sized * raised;
        _builder.Scene.Meshes.World[blocker] = lifted;
        _builder.Render();
        int movedDrawn = renderer.Statistics.ShadowTilesDrawn;

        firstDrawn.Should().Be(1, "the first frame draws the sun's tile");
        kept.Should().Be(1, "nothing moved, so the tile drawn the frame before still holds");
        keptDrawn.Should().Be(0);
        movedDrawn.Should().Be(1, "a caster moved, so its tile is drawn again");
    }

    [Fact]
    public void SomethingMovingDrawsTheStillShadowsAgainOnlyAsItStartsAndAsItRests()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        int blocker = PlaceFloorAndBlocker();
        _builder.Render();

        int moving = 0;
        for (int frame = 0; frame < 5; frame++)
        {
            _builder.Scene.Meshes.World[blocker] *= Matrix4x4.CreateTranslation(0.05f, 0, 0);
            _builder.Render();
            moving += renderer.Statistics.ShadowTilesDrawn;
        }

        uint[] after = _builder.Render();
        int resting = renderer.Statistics.ShadowTilesDrawn;
        for (int frame = 1; frame < CasterChanges.RestFrames + 5; frame++)
        {
            _builder.Render();
            resting += renderer.Statistics.ShadowTilesDrawn;
        }

        uint[] rested = _builder.Render();

        moving.Should().Be(1, "it is taken out of the still casters once, then drawn over them");
        resting.Should().Be(1, "once it has stood a while it is drawn with the still ones");
        rested.Should().Equal(after);
        using RendererTestsBuilder fresh = new RendererTestsBuilder();
        Renderer other = fresh.Build();
        other.Mood.SunDirection = renderer.Mood.SunDirection;
        MeshHandle floor = fresh.AddFloorMesh("Floor", false);
        fresh.Place(floor, 1, Vector3.Zero);
        fresh.Place(floor, 2, _builder.Scene.Meshes.World[blocker]);
        rested.Should().Equal(fresh.Render(), "the shadow lies where a renderer that never saw it move draws it");
    }

    [Fact]
    public void AMeshMadeAnewUnderTheSameHandleDrawsItsShadowAgain()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        Mesh floor = _builder.Graphics.Meshes.Add("Floor", RendererTestsBuilder.MakeFloor(false, Vector4.One));
        Mesh blocker = _builder.Graphics.Meshes.Add("Blocker", RendererTestsBuilder.MakeFloor(false, Vector4.One));
        _builder.Place(floor.Handle, 1, Vector3.Zero);
        _builder.Place(blocker.Handle, 2, new Vector3(0, 0.5f, 0), 0.25f);
        _builder.Render();
        _builder.Render();
        int kept = renderer.Statistics.ShadowTilesKept;

        _builder.Graphics.Meshes.Update(blocker, RendererTestsBuilder.MakeFloor(false, Vector4.One));
        _builder.Render();

        kept.Should().Be(1);
        renderer.Statistics.ShadowTilesDrawn.Should().Be(1);
    }

    [Fact]
    public void ACasterGoneOrHiddenTakesItsShadowWithIt()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        int blocker = PlaceFloorAndBlocker();
        MeshHandle mesh = _builder.Scene.Meshes.Mesh[blocker];
        uint[] shadowed = _builder.Render();

        _builder.Scene.Meshes.Mesh[blocker] = MeshHandle.None;
        uint[] hidden = _builder.Render();
        _builder.Scene.Meshes.Mesh[blocker] = mesh;
        uint[] shown = _builder.Render();
        _builder.Scene.Meshes.Count--;
        uint[] gone = _builder.Render();

        hidden.Should().NotEqual(shadowed);
        shown.Should().Equal(shadowed);
        gone.Should().Equal(hidden);
    }

    [Fact]
    public void WhatOnlyAKeptShadowHoldsIsNotListedAgain()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.Place(floor, 2, new Vector3(-3.2f, 3, 0), 0.25f);

        _builder.Render();
        int first = renderer.Context.Draws.Count;
        _builder.Render();

        first.Should().Be(2, "the second floor stands beside the view and shadows it");
        renderer.Context.Draws.Count.Should().Be(1);
        renderer.Statistics.ShadowTilesKept.Should().Be(1);
    }

    [Fact]
    public void ShadowsWhatAMeshHidesFromAPointLight()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        PlaceFloorAndBlocker();
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 4;
        lamp.Range = 3;
        lamp.CastsShadows = true;
        int row = _builder.Scene.PointLights.Add(new Vector3(-0.5f, 1, 0), lamp);

        uint[] shadowed = _builder.Render();
        int views = renderer.Context.ShadowViewCount;
        _builder.Scene.PointLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.Render();

        views.Should().Be(ShadowProjections.PointFaces, "a point light draws its shadow as six faces of a cube");
        int behind = RedAt(shadowed, PointShadowed);
        int behindUnshadowed = RedAt(unshadowed, PointShadowed);
        behind.Should().BeLessThan(behindUnshadowed - 20, "the blocker stands between the lamp and this part of the floor");
    }

    [Fact]
    public void APointLightLeaksNothingWhereItsShadowsFacesMeet()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero, 2);
        _builder.Place(floor, 2, new Vector3(0, 0.9f, 0), 0.25f);
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 40;
        lamp.Range = 6;
        lamp.CastsShadows = true;
        int row = _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);

        uint[] shadowed = _builder.Render();
        _builder.Scene.PointLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.Render();

        int leaks = 0;
        for (int index = 0; index < shadowed.Length; index++)
        {
            int column = index % RendererTestsBuilder.Size - Middle;
            int line = index / RendererTestsBuilder.Size - Middle;
            bool onTheShade = Math.Abs(column) <= 5 && Math.Abs(line) <= 5;
            if (!onTheShade && RendererTestsBuilder.Red(shadowed[index]) > 2)
            {
                leaks++;
            }
        }

        RedAt(unshadowed, PointShadowed).Should().BeGreaterThan(40, "the lamp reaches the floor");

        leaks.Should().Be(0, "the shade hides the whole floor from the lamp, the lines where two of its six views meet as well");
    }

    [Fact]
    public void ShadowsTheLampInViewWhenLampsFarAwayComeFirstInTheTable()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        PlaceFloorAndBlocker();
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 4;
        lamp.Range = 3;
        lamp.CastsShadows = true;
        for (int index = 0; index < 10; index++)
        {
            _builder.Scene.PointLights.Add(new Vector3(500 + (10 * index), 1, 0), lamp);
        }

        int row = _builder.Scene.PointLights.Add(new Vector3(-0.5f, 1, 0), lamp);

        uint[] shadowed = _builder.Render();
        int lights = renderer.Context.LightCount;
        int views = renderer.Context.ShadowViewCount;
        _builder.Scene.PointLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.Render();

        lights.Should().Be(1, "the ten lamps 500 units away light nothing in the picture and are left out");
        views.Should().Be(ShadowProjections.PointFaces, "only the lamp in view draws a shadow");
        RedAt(shadowed, PointShadowed).Should().BeLessThan(RedAt(unshadowed, PointShadowed) - 20, "the lamp in view has its shadow");
    }

    [Fact]
    public void KeepsALampOutsideTheViewWhoseBallReachesIntoIt()
    {
        Renderer renderer = _builder.Build();
        PointLight lamp = PointLight.Default();
        lamp.Range = 3;
        _builder.Scene.PointLights.Add(new Vector3(4, 0, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(5.5f, 0, 0), lamp);
        SpotLight spot = SpotLight.Default();
        spot.Range = 3;
        _builder.Scene.SpotLights.Add(new Vector3(0, 0, 4), Quaternion.Identity, spot);
        _builder.Scene.SpotLights.Add(new Vector3(0, 0, -5.5f), Quaternion.Identity, spot);

        _builder.Render();

        renderer.Context.LightCount.Should().Be(2, "the view is 4 units wide: a ball of 3 units at 4 reaches into it, one at 5.5 does not");
        renderer.Context.Lights[0].Position.Should().Be(new Vector3(4, 0, 0));
        renderer.Context.Lights[1].Position.Should().Be(new Vector3(0, 0, 4));
    }

    [Fact]
    public void GivesShadowTilesToTheLampsNearestTheFocusWhenTheRoomRunsOut()
    {
        Renderer renderer = _builder.Build();
        renderer.Focus = Vector3.Zero;
        PointLight lamp = PointLight.Default();
        lamp.Range = 20;
        lamp.CastsShadows = true;
        for (int index = 9; index >= 0; index--)
        {
            _builder.Scene.PointLights.Add(new Vector3(0.1f * index, 1, 0), lamp);
        }

        _builder.Render();

        ReadOnlySpan<GpuLight> lights = renderer.Context.Lights;
        lights.Length.Should().Be(10);
        for (int light = 0; light < lights.Length; light++)
        {
            bool near = lights[light].Position.X < 0.75f;
            (lights[light].Shadow != GpuLight.None).Should().Be(near, "eight lamps of the largest tiles fill the atlas, and the eight nearest the focus get them, whatever their order in the table");
        }

        renderer.Context.ShadowViewCount.Should().Be(8 * ShadowProjections.PointFaces);
    }

    [Fact]
    public void KeepsALampsShadowUntilAnotherIsClearlyNearer()
    {
        Renderer renderer = _builder.Build();
        renderer.Focus = Vector3.Zero;
        PointLight lamp = PointLight.Default();
        lamp.Range = 20;
        lamp.CastsShadows = true;
        for (int index = 0; index < 8; index++)
        {
            _builder.Scene.PointLights.Add(new Vector3(0.1f * (index + 1), 0, 0), lamp);
        }

        int comer = _builder.Scene.PointLights.Add(new Vector3(2, 0, 0), lamp);
        _builder.Render();
        bool farOff = renderer.Context.Lights[comer].Shadow != GpuLight.None;

        _builder.Scene.PointLights.X[comer] = 0.7f;
        _builder.RenderFrames(2);
        bool alittleNearer = renderer.Context.Lights[comer].Shadow != GpuLight.None;
        bool holder = renderer.Context.Lights[7].Shadow != GpuLight.None;
        _builder.Scene.PointLights.X[comer] = 0.5f;
        _builder.Render();

        farOff.Should().BeFalse();
        alittleNearer.Should().BeFalse("at 0.7 it is nearer than the holder at 0.8, but not by a fifth");
        holder.Should().BeTrue();
        (renderer.Context.Lights[comer].Shadow != GpuLight.None).Should().BeTrue("at 0.5 it is clearly nearer");
        (renderer.Context.Lights[7].Shadow != GpuLight.None).Should().BeFalse("and the farthest holder gave its tiles up");
    }

    [Fact]
    public void SizesALampsTilesByItsBallOnScreen()
    {
        Renderer renderer = _builder.Build();
        PointLight lamp = PointLight.Default();
        lamp.CastsShadows = true;
        lamp.Range = 20;
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);
        lamp.Range = 6;
        _builder.Scene.PointLights.Add(new Vector3(0.5f, 1, 0), lamp);
        lamp.Range = 3;
        _builder.Scene.PointLights.Add(new Vector3(1, 1, 0), lamp);

        _builder.Render();

        ReadOnlySpan<GpuLight> lights = renderer.Context.Lights;
        ReadOnlySpan<ShadowView> views = renderer.Context.ShadowViews;
        views[(int)lights[0].Shadow].Tile.Size.Should().Be(512, "a ball of 20 units is 640 pixels across in a picture 64 pixels high showing 4 units");
        views[(int)lights[1].Shadow].Tile.Size.Should().Be(256, "a ball of 6 units is 192 pixels across");
        views[(int)lights[2].Shadow].Tile.Size.Should().Be(128, "a ball of 3 units is 96 pixels across");
    }

    [Fact]
    public void KeepsWhatALampsTilesHoldWhileOtherLampsComeAndGo()
    {
        Renderer renderer = _builder.Build();
        renderer.Focus = Vector3.Zero;
        PlaceFloorAndBlocker();
        PointLight lamp = PointLight.Default();
        lamp.Range = 3;
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(1, 1, 0), lamp);
        _builder.Render();
        ShadowTile first = renderer.Context.ShadowViews[(int)renderer.Context.Lights[0].Shadow].Tile;

        _builder.Scene.PointLights.Add(new Vector3(0.2f, 1, 0), lamp);
        _builder.Render();
        int drawn = renderer.Statistics.ShadowTilesDrawn;
        int kept = renderer.Statistics.ShadowTilesKept;
        ShadowTile afterAnotherCame = renderer.Context.ShadowViews[(int)renderer.Context.Lights[0].Shadow].Tile;
        _builder.Scene.PointLights.Count = 1;
        _builder.Render();
        ShadowTile afterItLeft = renderer.Context.ShadowViews[(int)renderer.Context.Lights[0].Shadow].Tile;

        afterAnotherCame.SameAs(first).Should().BeTrue("the lamp keeps its tiles though a nearer lamp is served before it");
        drawn.Should().Be(ShadowProjections.PointFaces, "only the new lamp's six tiles are drawn");
        kept.Should().Be(ShadowProjections.PointFaces + 1, "the first lamp's still hold what was drawn, as the sun's does");
        afterItLeft.SameAs(first).Should().BeTrue();
        renderer.Statistics.ShadowTilesKept.Should().Be(ShadowProjections.PointFaces + 1);
    }

    [Fact]
    public void FiltersMaterialsAlongTheSlantEightTimesUnlessToldOtherwise()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        float most = _builder.Graphics.Device.MaxAnisotropy;

        _builder.Render();
        float byDefault = renderer.Context.MaterialSampler.Anisotropy;
        renderer.Anisotropy = 1;
        _builder.Render();
        float plain = renderer.Context.MaterialSampler.Anisotropy;
        renderer.Anisotropy = 64;
        _builder.Render();
        float asked = renderer.Context.MaterialSampler.Anisotropy;

        byDefault.Should().Be(Math.Min(8, most));
        plain.Should().Be(1);
        asked.Should().Be(Math.Min(16, most), "sixteen is the most the renderer asks for");
        renderer.Context.Sampler.Anisotropy.Should().Be(1, "the passes' own sampler stays plain");
    }

    [Fact]
    public void HandsOutLampShadowsWithoutAllocating()
    {
        Renderer renderer = _builder.Build();
        renderer.Focus = Vector3.Zero;
        PlaceFloorAndBlocker();
        PointLight lamp = PointLight.Default();
        lamp.Range = 6;
        lamp.CastsShadows = true;
        SpotLight spot = SpotLight.Default();
        spot.CastsShadows = true;
        for (int index = 0; index < 40; index++)
        {
            _builder.Scene.PointLights.Add(new Vector3(0.05f * index, 1, 0), lamp);
            _builder.Scene.SpotLights.Add(new Vector3(0, 1, 0.05f * index), Quaternion.Identity, spot);
        }

        _builder.RenderFrames(3);
        _builder.Scene.PointLights.X[39] = -0.01f;

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0, "a lamp that takes another's shadow is a frame like any other");
        renderer.Context.ShadowViewCount.Should().BeGreaterThan(48, "smaller tiles let more lamps have shadows than 48 tiles of the largest size did");
    }

    [Fact]
    public void ShadowsWhatAMeshHidesFromASpotLight()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        PlaceFloorAndBlocker();
        SpotLight spot = SpotLight.Default();
        spot.Intensity = 4;
        spot.Range = 3;
        spot.InnerConeAngle = 60;
        spot.OuterConeAngle = 70;
        spot.CastsShadows = true;
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        int row = _builder.Scene.SpotLights.Add(new Vector3(-0.5f, 1, 0), down, spot);

        uint[] shadowed = _builder.Render();
        int views = renderer.Context.ShadowViewCount;
        _builder.Scene.SpotLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.Render();

        views.Should().Be(1, "a spot light draws its shadow in one tile");
        int behind = RedAt(shadowed, PointShadowed);
        int behindUnshadowed = RedAt(unshadowed, PointShadowed);
        behind.Should().BeLessThan(behindUnshadowed - 20, "the blocker stands between the spot and this part of the floor");
    }

    [Fact]
    public void TintsWhatIsSeenThroughGlass()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        int pane = PlaceFloorAndBlocker();
        MaterialHandle bottle = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Bottle.slmat").Handle;
        MaterialHandle[] materials = new MaterialHandle[] { bottle };
        _builder.Scene.Meshes.SetMaterials(pane, materials);

        uint[] pixels = _builder.Render();

        uint through = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        uint beside = RendererTestsBuilder.Pixel(pixels, BesideBlocker, Middle);
        uint behind = RendererTestsBuilder.Pixel(pixels, BehindBlocker, Middle);
        RendererTestsBuilder.Green(through).Should().BeGreaterThan(RendererTestsBuilder.Red(through) + 20, "the white floor shows through green bottle glass");
        RendererTestsBuilder.Green(beside).Should().Be(RendererTestsBuilder.Red(beside), "beside the pane the floor stays grey");
        RendererTestsBuilder.Red(behind).Should().BeCloseTo(RendererTestsBuilder.Red(beside), 2, "glass casts no shadow where the slanted sun would lay it");
        renderer.Context.Targets.Behind.Should().NotBeNull("glass sees a copy of the scene behind it");
    }

    [Fact]
    public void LightsTheFogOfAFogVolume()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        FogVolume mist = FogVolume.Default();
        mist.Size = new Vector3(2, 2, 2);
        mist.Density = 2;
        mist.Color = new Vector3(1, 0.2f, 0.2f);
        mist.EdgeSoftness = 0;

        uint[] clear = _builder.Render();
        bool clearFog = renderer.Context.FogVolume != null;
        _builder.Scene.FogVolumes.Add(Vector3.Zero, Quaternion.Identity, mist);
        uint[] misty = _builder.Render();
        bool mistyFog = renderer.Context.FogVolume != null;

        uint before = RendererTestsBuilder.Pixel(clear, Middle, Middle);
        uint after = RendererTestsBuilder.Pixel(misty, Middle, Middle);
        clearFog.Should().BeFalse("neither the mood nor the scene has fog");
        mistyFog.Should().BeTrue();
        RendererTestsBuilder.Red(before).Should().Be(RendererTestsBuilder.Green(before));
        RendererTestsBuilder.Red(after).Should().BeGreaterThan(RendererTestsBuilder.Green(after) + 20, "the sun lights the red mist over the floor");
    }

    [Fact]
    public void DrawsTheSunsBeamsThroughTheAir()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        renderer.Mood.SunIntensity = 0.5f;
        PlaceFloorAndBlocker();
        renderer.Focus = Vector3.Zero;

        uint[] plain = _builder.Render();
        renderer.Mood.BeamIntensity = 1;
        uint[] beams = _builder.Render();

        int brighter = 0;
        int most = 0;
        for (int index = 0; index < plain.Length; index++)
        {
            int before = RendererTestsBuilder.Red(plain[index]);
            int after = RendererTestsBuilder.Red(beams[index]);
            most = Math.Max(most, after - before);
            if (after > before + 2)
            {
                brighter++;
            }
        }

        most.Should().BeGreaterThan(10, "the blocker's shade beside the lit air shows the sun's beams");
        brighter.Should().BeGreaterThan(1000, "the sun lights the air between the camera and the floor");
    }

    [Fact]
    public void LetsRainFallRoundTheCamera()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();

        uint[] dry = _builder.Render();
        renderer.Mood.Rain = 1;
        uint[] wet = _builder.Render();

        int streaked = 0;
        for (int index = 0; index < dry.Length; index++)
        {
            int before = RendererTestsBuilder.Red(dry[index]);
            int after = RendererTestsBuilder.Red(wet[index]);
            if (after > before)
            {
                streaked++;
            }
        }

        streaked.Should().BeGreaterThan(20, "rain streaks fall across the view");
    }

    [Fact]
    public void RainFallsWithTheScenesTimeAndHangsWhileItRests()
    {
        Renderer renderer = _builder.Build();
        _builder.LookAhead();
        renderer.Mood.Rain = 1;
        _builder.Scene.Time = 10;

        uint[] first = _builder.Render();
        uint[] resting = _builder.Render();
        _builder.Scene.Time = 10.05;
        uint[] later = _builder.Render();

        resting.Should().Equal(first);
        later.Should().NotEqual(first);
    }

    [Fact]
    public void DrawsALineRoundAnOutlinedMesh()
    {
        _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);

        uint[] plain = _builder.Render();
        _builder.Scene.Meshes.Outline[row] = new Vector4(1, 0, 0, 1);
        uint[] outlined = _builder.Render();

        // The floor spans columns 16 to 47; the line lies just outside it.
        int before = RedAt(plain, 15);
        int after = RedAt(outlined, 15);
        uint line = RendererTestsBuilder.Pixel(outlined, 15, Middle);
        before.Should().BeLessThan(20, "nothing stands beside the floor");
        after.Should().BeGreaterThan(150, "a red line runs round the floor");
        RendererTestsBuilder.Green(line).Should().BeLessThan(40);
    }

    [Fact]
    public void ShowsTheNormalsInPlaceOfTheLitFrame()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        renderer.DebugView = DebugView.Normal;

        uint[] pixels = _builder.Render();

        // The floor faces +Y: half of each axis plus half is (0.5, 1, 0.5).
        uint normal = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        uint empty = RendererTestsBuilder.Pixel(pixels, Corner, Corner);
        RendererTestsBuilder.Green(normal).Should().BeGreaterThan(RendererTestsBuilder.Red(normal) + 40, "the floor's normal points up");
        RendererTestsBuilder.Red(normal).Should().BeCloseTo(RendererTestsBuilder.Blue(normal), 4);
        RendererTestsBuilder.Green(empty).Should().BeLessThan(10, "nothing was drawn at the corner");
    }

    [Fact]
    public void MeltsWhatLiesBeyondTheHazesStartIntoItsColour()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        uint[] clear = _builder.Render();
        renderer.Mood.HazeDensity = 1;
        renderer.Mood.HazeStart = 2;
        renderer.Mood.HazeColor = new Vector3(0.8f, 0.1f, 0.1f);
        renderer.Mood.HazeFromSky = 0;
        uint[] hazy = _builder.Render();

        uint before = RendererTestsBuilder.Pixel(clear, Middle, Middle);
        uint after = RendererTestsBuilder.Pixel(hazy, Middle, Middle);
        RendererTestsBuilder.Red(before).Should().Be(RendererTestsBuilder.Green(before), "the white floor is grey without haze");
        RendererTestsBuilder.Red(after).Should().BeGreaterThan(RendererTestsBuilder.Green(after) + 50, "the floor lies 8 units past the haze's start");
    }

    [Fact]
    public void BurnsWhatStandsNearerThanTheFocus()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.DepthFades = false;

        uint[] plain = _builder.Render();
        renderer.DepthFades = true;
        renderer.DepthFade = new DepthFade(0, 1, 0, 1, 0, 0, 0);
        renderer.Focus = new Vector3(0, -5, 0);
        uint[] burned = _builder.Render();

        int before = RedAt(plain, Middle);
        int after = RedAt(burned, Middle);
        before.Should().BeGreaterThan(20, "the ambient light shows the floor, in mid-tones a burn sinks");
        after.Should().BeLessThan(before - 10, "the floor stands 5 units nearer the camera than the focus");
    }

    [Fact]
    public void DrawsMeshesOfManyKindsInOneCallEachWhereItStands()
    {
        Renderer renderer = _builder.Build();
        MeshHandle red = _builder.AddFloorMesh("Red", new Vector4(1, 0, 0, 1));
        MeshHandle green = _builder.AddFloorMesh("Green", new Vector4(0, 1, 0, 1));
        MeshHandle blue = _builder.AddFloorMesh("Blue", new Vector4(0, 0, 1, 1));
        _builder.Place(red, 1, new Vector3(-1, 0, 0), 0.25f);
        _builder.Place(green, 2, Vector3.Zero, 0.25f);
        _builder.Place(blue, 3, new Vector3(1, 0, 0), 0.25f);

        uint[] pixels = _builder.Render();

        uint left = RendererTestsBuilder.Pixel(pixels, Middle - 16, Middle);
        uint centre = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        uint right = RendererTestsBuilder.Pixel(pixels, Middle + 16, Middle);
        RendererTestsBuilder.Red(left).Should().BeGreaterThan(RendererTestsBuilder.Green(left) + 40);
        RendererTestsBuilder.Green(centre).Should().BeGreaterThan(RendererTestsBuilder.Red(centre) + 40);
        RendererTestsBuilder.Blue(right).Should().BeGreaterThan(RendererTestsBuilder.Red(right) + 40);
        renderer.Statistics.Drawn.Should().Be(3);
        renderer.Statistics.MeshCalls.Should().Be(1 + renderer.Statistics.ShadowTilesDrawn, "the view and each shadow tile take one call for all three");
    }

    [Fact]
    public void DrawsEveryCopyOfAnInstanceBatch()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        Vector3[] places = new Vector3[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0) };
        _builder.AddBatch(floor, 1, 0.25f, places);

        uint[] pixels = _builder.Render();

        // Each copy is half a unit square, 8 pixels, centred 16 pixels either side of the middle.
        RedAt(pixels, Middle - 16).Should().BeGreaterThan(60, "the left copy stands here");
        RedAt(pixels, Middle + 16).Should().BeGreaterThan(60, "the right copy stands here");
        RedAt(pixels, Middle).Should().BeLessThan(20, "nothing stands between them");
        renderer.Statistics.BatchesDrawn.Should().Be(1);
        renderer.Statistics.CopiesSubmitted.Should().Be(2);
    }

    [Fact]
    public void CullsTheCopiesOfABatchTheViewMissesOnTheGpu()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        Vector3[] places = new Vector3[] { Vector3.Zero, new Vector3(10, 0, 0), new Vector3(20, 0, 0) };
        _builder.AddBatch(floor, 1, 0.25f, places);

        for (int frame = 0; frame < 4; frame++)
        {
            _builder.Render();
        }

        renderer.Statistics.CopiesSubmitted.Should().Be(3, "the batch's box reaches into the view");
        renderer.Statistics.CopiesDrawn.Should().Be(1, "only the copy at the middle is in the view");
    }

    [Fact]
    public void LeavesOutABatchWhollyOutsideTheView()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        Vector3[] places = new Vector3[] { new Vector3(100, 0, 0) };
        _builder.AddBatch(floor, 1, 1, places);

        _builder.Render();

        renderer.Statistics.BatchesCulled.Should().Be(1);
        renderer.Statistics.Drawn.Should().Be(0);
    }

    [Fact]
    public void DrawsABatchsStandInBeyondItsDistance()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        MeshHandle coarse = _builder.AddFloorMesh("Coarse floor", false);
        Vector3[] places = new Vector3[] { Vector3.Zero };
        int row = _builder.AddBatch(floor, 1, 1, places);
        _builder.Scene.InstanceBatches.StandIn[row] = coarse;
        _builder.Scene.InstanceBatches.StandInDistance[row] = 5;

        _builder.Render();
        MeshHandle near = renderer.Context.Draws.Mesh[renderer.Context.BatchDrawStart];
        renderer.Focus = new Vector3(0, 0, 20);
        _builder.Render();
        MeshHandle far = renderer.Context.Draws.Mesh[renderer.Context.BatchDrawStart];

        (near == coarse).Should().BeTrue("the camera is 10 units from the batch, past its stand-in distance");
        (far == coarse).Should().BeTrue();
        renderer.Focus = Vector3.Zero;
        _builder.Render();
        MeshHandle close = renderer.Context.Draws.Mesh[renderer.Context.BatchDrawStart];
        (close == floor).Should().BeTrue("the focus stands inside the batch's box");
    }

    [Fact]
    public void ShadowsWhatABatchHidesFromTheSun()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        Vector3[] places = new Vector3[] { new Vector3(0, 0.5f, 0) };
        _builder.AddBatch(floor, 2, 0.25f, places);

        uint[] shadowed = _builder.Render();
        renderer.Mood.SunShadowDistance = 0;
        uint[] unshadowed = _builder.Render();

        int behind = RedAt(shadowed, BehindBlocker);
        int behindUnshadowed = RedAt(unshadowed, BehindBlocker);
        behind.Should().BeLessThan(behindUnshadowed - 20, "the batch's copy half a unit up hides this from the slanted sun");
    }

    [Fact]
    public void DrawsAFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        PointLight lamp = PointLight.Default();
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);
        FogVolume mist = FogVolume.Default();
        _builder.Scene.FogVolumes.Add(Vector3.Zero, Quaternion.Identity, mist);
        Vector3[] places = new Vector3[] { new Vector3(0, 0.5f, 0) };
        _builder.AddBatch(floor, 2, 0.25f, places);
        renderer.Mood.BeamIntensity = 1;
        for (int frame = 0; frame < 4; frame++)
        {
            _builder.Render();
        }

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0, "a frame like the last reuses everything it made");
    }

    /// <summary>The 2 unit floor at the origin and a half unit square of it half a unit above its middle, returning the square's row.</summary>
    private int PlaceFloorAndBlocker()
    {
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        return _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);
    }

    /// <summary>The red of the pixel in the column on the middle row.</summary>
    private static int RedAt(uint[] pixels, int column)
    {
        uint pixel = RendererTestsBuilder.Pixel(pixels, column, Middle);
        return RendererTestsBuilder.Red(pixel);
    }

    private static void TurnOffTheSky(Renderer renderer)
    {
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Ambient = 0;
    }

#if DEBUG
    [Fact]
    public void DrawsOnceInAFrameInDevelopmentBuilds()
    {
        _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.Render();

        Exception? thrown = _builder.RenderTwiceInAFrame();
        Action next = () => _builder.Render();

        thrown.Should().BeOfType<InvalidOperationException>().Which.Message.Should().StartWith("A renderer draws once in a frame");
        next.Should().NotThrow("the frame after is a frame of its own");
    }
#endif
}

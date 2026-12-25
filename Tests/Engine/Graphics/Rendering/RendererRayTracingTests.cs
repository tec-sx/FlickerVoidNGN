using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererRayTracingTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;

    // Columns of the floor, 16 pixels a unit from x = 0 at the middle: half a unit right, where the blocker's shadow from a sun
    // slanted to +x falls, half a unit left, beside the blocker, and 0.6 right, behind it from a lamp 1 unit up at x = -0.5.
    private const int BehindBlocker = 40;
    private const int BesideBlocker = 24;
    private const int LampShadowed = 42;

    // How far, in steps of red, a filtered picture may lie from the settled one where a plank passed, and on a first frame.
    private const double TrailAllowed = 1.8;
    private const double FirstFrameAllowed = 3;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();
    private Renderer? _yard;

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TracesTheSunsShadowInPlaceOfItsMap()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        PlaceFloorAndBlocker();

        uint[] pixels = _builder.RenderFrames(4);

        renderer.Context.RayShadows.Should().NotBeNull();
        renderer.Context.ShadowViewCount.Should().Be(0, "rays trace the sun's shadow, so its map isn't drawn");
        RedAt(pixels, BehindBlocker).Should().BeLessThan(RedAt(pixels, BesideBlocker) - 20, "the blocker half a unit up hides this from the slanted sun");
    }

    [Fact]
    public void ASurfaceWhoseSmoothNormalLeansAwayFromTheCameraDoesNotShadeItself()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(-1, -1, 0));
        MeshData data = RendererTestsBuilder.MakeFloor(false, Vector4.One);
        VertexAttributes[] attributes = data.Attributes.ToArray();
        for (int i = 0; i < attributes.Length; i++)
        {
            attributes[i] = new VertexAttributes(Vector3.Normalize(new Vector3(0.19f, 0.98f, 0)), attributes[i].Uv);
        }

        data.Attributes = attributes;
        Mesh ridge = _builder.Graphics.Meshes.Add("Ridge", in data);
        // Seen from above it stands almost on its edge, 5 degrees toward the camera, and its smooth normal leans 6 degrees away.
        Matrix4x4 world = Matrix4x4.CreateRotationZ(-85 * MathF.PI / 180);
        _builder.Place(ridge.Handle, 1, in world);

        int shadowed = RedAt(_builder.RenderFrames(4), Middle);
        renderer.Mood.ShadowDarkness = 0;
        int unshadowed = RedAt(_builder.RenderFrames(4), Middle);

        shadowed.Should().Be(unshadowed, "nothing stands between it and the sun, as at a rounded edge seen against what lies behind");
    }

    [Fact]
    public void TracesTheShadowOfAMeshNeitherTheCameraNorAMapSees()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        _builder.Place(floor, 2, new Vector3(-3, 3.5f, 0), 0.25f);

        uint[] pixels = _builder.RenderFrames(4);

        renderer.Statistics.Visible.Should().Be(1, "the blocker stands outside the view");
        renderer.Context.ShadowViewCount.Should().Be(0);
        RedAt(pixels, BehindBlocker).Should().BeLessThan(RedAt(pixels, BesideBlocker) - 20, "the sun's ray from here meets the blocker up to the left");
    }

    [Fact]
    public void TracesTheShadowOfAPointLightInPlaceOfItsMap()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        TurnOffTheSky(renderer);
        PlaceFloorAndBlocker();
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 4;
        lamp.Range = 3;
        lamp.CastsShadows = true;
        int row = _builder.Scene.PointLights.Add(new Vector3(-0.5f, 1, 0), lamp);

        uint[] shadowed = _builder.RenderFrames(4);
        int views = renderer.Context.ShadowViewCount;
        uint traced = renderer.Context.GetRayShadowLamp(0);
        _builder.Scene.PointLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.RenderFrames(4);

        views.Should().Be(0, "rays trace the lamp's shadow, so its six faces aren't drawn");
        traced.Should().Be(0u);
        RedAt(shadowed, LampShadowed).Should().BeLessThan(RedAt(unshadowed, LampShadowed) - 20, "the blocker stands between the lamp and this part of the floor");
    }

    [Fact]
    public void TracesTheShadowOfASpotLightInPlaceOfItsMap()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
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

        uint[] shadowed = _builder.RenderFrames(4);
        int views = renderer.Context.ShadowViewCount;
        _builder.Scene.SpotLights.CastsShadows[row] = false;
        uint[] unshadowed = _builder.RenderFrames(4);

        views.Should().Be(0, "rays trace the spot's shadow, so its tile isn't drawn");
        RedAt(shadowed, LampShadowed).Should().BeLessThan(RedAt(unshadowed, LampShadowed) - 20, "the blocker stands between the spot and this part of the floor");
    }

    [Fact]
    public void TracesTheShadowsOfTheLampsNearestTheFocusAndKeepsEachItsChannel()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Focus = Vector3.Zero;
        PointLight lamp = PointLight.Default();
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(1.5f, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0.3f, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0.6f, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0.9f, 1, 0), lamp);
        _builder.Render();
        uint farthest = renderer.Context.Lights[0].RayShadow;
        uint second = renderer.Context.Lights[2].RayShadow;
        uint third = renderer.Context.Lights[3].RayShadow;

        _builder.Scene.PointLights.X[0] = 0.1f;
        _builder.Render();

        farthest.Should().Be(GpuLight.None, "three lamps are nearer the focus, whatever the table's order");
        renderer.Context.Lights[1].RayShadow.Should().Be(1u, "the nearest lamp took the first channel");
        second.Should().Be(2u);
        third.Should().Be(3u);
        renderer.Context.Lights[0].RayShadow.Should().Be(3u, "the lamp that came nearest takes the channel the farthest holder lost");
        renderer.Context.Lights[2].RayShadow.Should().Be(2u, "and a lamp that keeps a channel keeps the same one, as its history is its shadow's");
        renderer.Context.Lights[3].RayShadow.Should().Be(GpuLight.None);
        renderer.Context.GetRayShadowLamp(2).Should().Be(0u, "the third channel traces the first light of the frame now");
    }

    [Fact]
    public void DrawsOnWhenTheLampsOfTheFirstChannelsLeaveTheView()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Focus = Vector3.Zero;
        PointLight lamp = PointLight.Default();
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0.3f, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0.6f, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0.9f, 1, 0), lamp);
        _builder.Render();

        _builder.Scene.PointLights.X[0] = 500;
        _builder.Scene.PointLights.X[1] = 500;
        _builder.Render();

        renderer.Context.LightCount.Should().Be(1);
        renderer.Context.Lights[0].RayShadow.Should().Be(3u, "the lamp left keeps its channel, as its history is its shadow's");
        renderer.Context.GetRayShadowLamp(0).Should().Be(GpuLight.None);
    }

    [Fact]
    public void KeepsALampOutsideTheViewThatLightsTheProbesTheFrameTraces()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PointLight lamp = PointLight.Default();
        lamp.Range = 3;
        _builder.Scene.PointLights.Add(new Vector3(12, 0, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(40, 0, 0), lamp);
        _builder.Render();
        int withoutProbes = renderer.Context.LightCount;

        _builder.Scene.ProbeVolumes.Add(1, Vector3.Zero, new Vector3(20, 4, 20), 2, 2, 2);
        _builder.Render();

        withoutProbes.Should().Be(0, "neither lamp's ball reaches the view");
        renderer.Context.LightCount.Should().Be(1, "the lamp at 12 lights the box of traced probes, which ends at 10; the one at 40 does not");
    }

    [Fact]
    public void TracesThreeLampsShadowsAndMapsTheRest()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        TurnOffTheSky(renderer);
        PlaceFloorAndBlocker();
        for (int index = 0; index < 4; index++)
        {
            PointLight lamp = PointLight.Default();
            lamp.CastsShadows = true;
            Vector3 place = new Vector3(-0.6f + (0.4f * index), 1, 0);
            _builder.Scene.PointLights.Add(place, lamp);
        }

        _builder.Render();

        for (int slot = 0; slot < ShadowRayPass.LampSlots; slot++)
        {
            renderer.Context.GetRayShadowLamp(slot).Should().NotBe(GpuLight.None, "a frame traces three lamps' shadows");
        }

        renderer.Context.ShadowViewCount.Should().Be(ShadowProjections.PointFaces, "the fourth lamp's shadow is drawn as six faces of a cube");
    }

    [Fact]
    public void StillDrawsTheSunsMapForTheBeamsWhileTracing()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        renderer.Mood.BeamIntensity = 1;
        PlaceFloorAndBlocker();

        _builder.Render();

        renderer.Context.ShadowViewCount.Should().Be(1, "the beams walk through the air by the sun's map");
        renderer.Context.RayShadows.Should().NotBeNull("the surfaces still take the traced shadow");
    }

    [Fact]
    public void TracesTheShadowOfABatchsCopies()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        Vector3[] places = new Vector3[] { new Vector3(0, 0.5f, 0) };
        _builder.AddBatch(floor, 2, 0.25f, places);

        uint[] pixels = _builder.RenderFrames(4);

        RedAt(pixels, BehindBlocker).Should().BeLessThan(RedAt(pixels, BesideBlocker) - 20, "the batch's copy half a unit up hides this from the slanted sun");
    }

    [Fact]
    public void KeepsAMeshsRayStructureWhileNoDrawUsesIt()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        PlaceFloor();
        MeshHandle other = _builder.AddFloorMesh("Blocker", false);
        int blocker = _builder.Place(other, 2, new Vector3(0, 0.5f, 0), 0.25f);

        _builder.Render();
        int built = renderer.Statistics.RayStructuresBuilt;
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.OutlineOnly;
        _builder.Render();
        int unused = renderer.Statistics.RayStructuresUnused;
        long bytes = renderer.Statistics.RayStructureBytesUnused;
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.None;
        _builder.Render();

        built.Should().Be(2, "the floor's and the blocker's");
        unused.Should().Be(1, "rays pass the blocker now, and its structure waits");
        bytes.Should().BeGreaterThan(0);
        renderer.Statistics.RayStructuresBuilt.Should().Be(0, "the blocker came back to the structure it left");
        renderer.Statistics.RayStructuresUnused.Should().Be(0);
    }

    [Fact]
    public void BuildsAMeshsRayStructureAgainWhenTheBudgetIsNone()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.RayStructureBudget = 0;
        PlaceFloor();
        MeshHandle other = _builder.AddFloorMesh("Blocker", false);
        int blocker = _builder.Place(other, 2, new Vector3(0, 0.5f, 0), 0.25f);

        _builder.Render();
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.OutlineOnly;
        _builder.Render();
        int unused = renderer.Statistics.RayStructuresUnused;
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.None;
        _builder.Render();

        unused.Should().Be(0);
        renderer.Statistics.RayStructuresBuilt.Should().Be(1);
    }

    [Fact]
    public void LetsRaysPassThroughOutlineOnlyMeshes()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        int blocker = PlaceFloorAndBlocker();
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.OutlineOnly;

        uint[] pixels = _builder.RenderFrames(4);

        RedAt(pixels, BehindBlocker).Should().BeCloseTo(RedAt(pixels, BesideBlocker), 2, "an outline casts no shadow");
    }

    [Fact]
    public void TracesTheAmbientOcclusionOfAPlankTheViewCannotSee()
    {
        Renderer renderer = _builder.Build();
        TurnOffTheSky(renderer);
        renderer.Mood.Ambient = 1;
        renderer.Mood.AmbientOcclusion = 1;
        renderer.Mood.AmbientOcclusionRadius = 0.5f;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);

        // Turned to face the floor, so the camera above sees only its back, which isn't drawn.
        Matrix4x4 sized = Matrix4x4.CreateScale(0.25f);
        Matrix4x4 turned = Matrix4x4.CreateRotationX(MathF.PI);
        Matrix4x4 raised = Matrix4x4.CreateTranslation(0.5f, 0.3f, 0);
        Matrix4x4 facingDown = sized * turned;
        Matrix4x4 world = facingDown * raised;
        BoundingSphere local = _builder.Graphics.Meshes.GetBounds(floor);
        BoundingSphere bounds = local.Transform(world);
        _builder.Scene.Meshes.Add(2, world, floor, bounds);

        uint[] screen = _builder.RenderFrames(4);
        _builder.TraceRays();
        uint[] traced = _builder.RenderFrames(16);

        RedAt(screen, BehindBlocker).Should().BeCloseTo(RedAt(screen, BesideBlocker), 2, "the screen holds nothing of the plank for its occlusion to find");
        RedAt(traced, BehindBlocker).Should().BeLessThan(RedAt(traced, BesideBlocker) - 20, "rays from the floor meet the plank over it");
    }

    [Fact]
    public void OnlyTheFrontOfAThingTakesTheAmbientLight()
    {
        // Seen from its back a face is not there, so what lies within a closed shape, such as the ground under a bough's solid, is not black.
        int without = SeeUnderAPlank(false, false);
        int backTurned = SeeUnderAPlank(true, false);
        int twoSided = SeeUnderAPlank(true, true);

        backTurned.Should().BeCloseTo(without, 2);
        twoSided.Should().BeLessThan(without - 20, "a leaf has no back");
    }

    [Fact]
    public void AMovingThingsShadowIsAsDarkAsAStillOnes()
    {
        MeshHandle floor = PlaceTheFilteredYard();
        int plank = _builder.Place(floor, 2, new Vector3(-0.75f, 0.5f, 0), 0.25f);
        _builder.RenderFrames(24);

        // Two pixels a frame; at the end the plank covers columns 32 to 39 and its shadow falls on 40 to 47.
        uint[] moving = MoveThePlank(plank, -0.75f, 0.25f, 8);
        uint[] settled = _builder.RenderFrames(32);

        double movingShadow = MeanRed(moving, 40, 46);
        double settledShadow = MeanRed(settled, 40, 46);
        double lit = MeanRed(settled, 17, 20);
        settledShadow.Should().BeLessThan(lit - 20, "the plank half a unit up hides this from the slanted sun");
        movingShadow.Should().BeApproximately(settledShadow, 5, "a hard shadow follows its caster at once, all but the pixel at its front");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(30)]
    public void AMovingThingsHalfShadowIsAsDarkAsAStillOnes(float sunAngle)
    {
        MeshHandle floor = PlaceTheFilteredYard();
        _yard!.Mood.SunAngle = sunAngle;
        int plank = _builder.Place(floor, 2, new Vector3(-0.75f, 0.5f, 0), 0.25f);
        _builder.RenderFrames(24);

        uint[] moving = MoveThePlank(plank, -0.75f, 0.25f, 8);
        uint[] settled = _builder.RenderFrames(32);

        double movingShadow = MeanRed(moving, 40, 46);
        double settledShadow = MeanRed(settled, 40, 46);
        movingShadow.Should().BeApproximately(settledShadow, 10, "a half shadow two or six pixels wide takes this frame's mean where its history is of another place");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingTheAntiAliasingWhileAThingMovesLeavesNoOldShadow(bool upscaler)
    {
        if (upscaler)
        {
            _builder.WithStandInUpscaler();
        }

        MeshHandle floor = PlaceTheFilteredYard();
        int plank = _builder.Place(floor, 2, new Vector3(-0.75f, 0.5f, 0), 0.25f);
        _yard!.AntiAliasing = AntiAliasing.Msaa4x;
        _builder.RenderFrames(24);

        // The shadow lay on columns 24 to 31; each choice draws two of the eight frames of the plank's way to columns 32 to 39.
        AntiAliasing[] choices = new AntiAliasing[] { AntiAliasing.Off, AntiAliasing.Cmaa2, AntiAliasing.Dlaa, AntiAliasing.DlssQuality, AntiAliasing.Msaa4x };
        uint[] moving = Array.Empty<uint>();
        float x = -0.75f;
        foreach (AntiAliasing choice in choices)
        {
            _yard.AntiAliasing = choice;
            moving = MoveThePlank(plank, x, x + 0.2f, 2);
            x += 0.2f;
        }

        uint[] settled = _builder.RenderFrames(32);

        double movingShadow = MeanRed(moving, 40, 46);
        double settledShadow = MeanRed(settled, 40, 46);
        double left = RootMeanSquare(moving, settled, 16, 30);
        movingShadow.Should().BeApproximately(settledShadow, 5, "the shadow is where the plank is whatever the choice was a frame ago");
        left.Should().BeLessThan(TrailAllowed, "and no choice's history keeps it where it was");
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(30, 4.3)]
    public void AMovingThingsShadowKeepsItsHistory(float sunAngle, double allowed)
    {
        MeshHandle floor = PlaceTheFilteredYard();
        _yard!.Mood.SunAngle = sunAngle;
        int plank = _builder.Place(floor, 2, new Vector3(-0.75f, 0.5f, 0), 0.25f);
        _builder.RenderFrames(24);

        // The shadow ends on columns 40 to 47; its edges and half shadows lie within two pixels more.
        uint[] moving = MoveThePlank(plank, -0.75f, 0.25f, 8);
        uint[] settled = _builder.RenderFrames(32);

        double grains = RootMeanSquare(moving, settled, 38, 49);
        grains.Should().BeLessThan(allowed, "the shadow's history is read where the shadow was, by its caster's motion at the ray's hit");
    }

    [Fact]
    public void TheFloorAMovingThingLeavesShowsNoTrail()
    {
        MeshHandle floor = PlaceTheFilteredYard();
        int plank = _builder.Place(floor, 2, new Vector3(-0.75f, 0.5f, 0), 0.25f);
        _builder.RenderFrames(24);

        // The plank was over columns 16 to 23 and its shadow on 24 to 31, where it passed over since.
        uint[] moving = MoveThePlank(plank, -0.75f, 0.25f, 8);
        uint[] settled = _builder.RenderFrames(32);

        double left = RootMeanSquare(moving, settled, 16, 30);
        left.Should().BeLessThan(TrailAllowed, "neither the shadow nor the occlusion's grains stay where the plank was");
    }

    [Fact]
    public void TheFirstFrameAfterACutIsSmoothedInSpace()
    {
        MeshHandle floor = PlaceTheFilteredYard();
        _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);
        uint[] settled = _builder.RenderFrames(32);

        _builder.Scene.Cuts++;
        uint[] first = _builder.Render();

        double grains = RootMeanSquare(first, settled, 16, 47);
        grains.Should().BeLessThan(FirstFrameAllowed, "a frame without history takes its mean from the pixels round each pixel");
    }

    [Fact]
    public void AStillPictureKeepsItsShadowsEdgeSharp()
    {
        MeshHandle floor = PlaceTheFilteredYard();
        _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);

        uint[] settled = _builder.RenderFrames(32);

        // The shadow falls on columns 36 to 43: its last pixel but one is dark, the next but one beyond it lit.
        double inside = MeanRed(settled, 42, 42);
        double outside = MeanRed(settled, 46, 46);
        double lit = MeanRed(settled, 17, 20);
        double dark = MeanRed(settled, 38, 41);
        inside.Should().BeApproximately(dark, 4, "a hard shadow is dark to its edge");
        outside.Should().BeApproximately(lit, 6, "and the floor beside it lit");
    }

    [Fact]
    public void DrawsATracedFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = PlaceFloor();
        _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);
        PointLight lamp = PointLight.Default();
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);
        Vector3[] places = new Vector3[] { new Vector3(0.5f, 0.5f, 0.5f) };
        _builder.AddBatch(floor, 3, 0.25f, places);
        _builder.Scene.ProbeVolumes.Add(1, new Vector3(0, 0.5f, 0), new Vector3(2, 1, 2), 2, 1, 2);
        for (int frame = 0; frame < 4; frame++)
        {
            _builder.Render();
        }

        long allocated = _builder.MeasureRender();

        renderer.Context.TracesProbes.Should().BeTrue();
        allocated.Should().Be(0, "a traced frame like the last reuses every structure it built and its live probes");
    }

    /// <summary>The 2 unit floor at the origin, returning its mesh.</summary>
    private MeshHandle PlaceFloor()
    {
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        return floor;
    }

    /// <summary>The 2 unit floor at the origin and a half unit square of it half a unit above its middle, returning the square's row.</summary>
    private int PlaceFloorAndBlocker()
    {
        MeshHandle floor = PlaceFloor();
        return _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);
    }

    /// <summary>The floor under a sun slanted to +x with the ambient light's occlusion, both traced and filtered, returning the floor's mesh.</summary>
    private MeshHandle PlaceTheFilteredYard()
    {
        Renderer renderer = _builder.Build();
        _yard = renderer;
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        renderer.Mood.AmbientOcclusion = 1;
        renderer.Mood.AmbientOcclusionRadius = 0.6f;
        return PlaceFloor();
    }

    /// <summary>Draws the frames in which the plank goes along x from one place to the other in even steps, returning the last.</summary>
    private uint[] MoveThePlank(int plank, float from, float to, int frames)
    {
        uint[] pixels = Array.Empty<uint>();
        for (int frame = 1; frame <= frames; frame++)
        {
            float x = from + ((to - from) * frame / frames);
            _builder.Scene.Meshes.World[plank] = Matrix4x4.CreateScale(0.25f) * Matrix4x4.CreateTranslation(x, 0.5f, 0);
            _builder.Scene.Meshes.BoundsX[plank] = x;
            pixels = _builder.Render();
        }

        return pixels;
    }

    /// <summary>The mean red of the columns, both counted, on the six rows round the middle.</summary>
    /// <summary>The red of a floor in ambient light alone under a plank none sees, its back to the floor.</summary>
    private static int SeeUnderAPlank(bool placed, bool twoSided)
    {
        using RendererTestsBuilder builder = new RendererTestsBuilder();
        Renderer renderer = builder.Build();
        builder.TraceRays();
        TurnOffTheSky(renderer);
        renderer.Mood.Ambient = 1;
        renderer.Mood.AmbientOcclusion = 1;
        renderer.Mood.AmbientOcclusionRadius = 0.5f;
        MeshHandle floor = builder.AddFloorMesh("Floor", false);
        builder.Place(floor, 1, Vector3.Zero);
        if (placed)
        {
            int plank = builder.Place(floor, 2, new Vector3(0.5f, 0.3f, 0), 0.25f);
            builder.Scene.Meshes.Flags[plank] = MeshFlags.ShadowOnly;
            if (twoSided)
            {
                MaterialHandle[] materials = new MaterialHandle[] { builder.Resources.Load<Material>("Engine/Rendering/Materials/Cloth Banner.slmat").Handle };
                builder.Scene.Meshes.SetMaterials(plank, materials);
            }
        }

        return RedAt(builder.RenderFrames(16), BehindBlocker);
    }

    private static double MeanRed(uint[] pixels, int first, int last)
    {
        double sum = 0;
        int count = 0;
        for (int row = Middle - 3; row < Middle + 3; row++)
        {
            for (int column = first; column <= last; column++)
            {
                sum += RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column, row));
                count++;
            }
        }

        return sum / count;
    }

    /// <summary>How far the picture's red lies from the other's over the columns, both counted, on the sixteen rows round the middle.</summary>
    private static double RootMeanSquare(uint[] pixels, uint[] other, int first, int last)
    {
        double sum = 0;
        int count = 0;
        for (int row = Middle - 8; row < Middle + 8; row++)
        {
            for (int column = first; column <= last; column++)
            {
                double off = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column, row)) - (double)RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(other, column, row));
                sum += off * off;
                count++;
            }
        }

        return Math.Sqrt(sum / count);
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
}

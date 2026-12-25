using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>
/// Whatever number the level above writes into the camera, the mood or the scene's tables, a frame is drawn, the renderer tells of
/// it once, and the frames after it are as they were: nothing that is not finite stays in what the renderer keeps between frames.
/// </summary>
public sealed class RendererOddNumberTests : IDisposable
{
    private const string Told = "numbers the picture cannot take";

    private static readonly string[] Doors = new string[]
    {
        "mesh.world", "mesh.bounds", "mesh.radius.nan", "mesh.radius.infinite", "camera.view", "camera.position", "lens.height",
        "lens.height.zero", "lens.near", "lens.far.before.near", "lens.angle", "lens.angle.flat", "lens.near.zero",
        "mood.exposure", "mood.sun.direction", "mood.sun.nowhere", "mood.moon.nowhere", "mood.ambient", "mood.fog",
        "mood.fog.wind", "mood.sun.infinite", "mood.haze", "fog.position", "fog.size", "fog.density", "fog.turn", "fog.turn.none",
        "indoor.min", "indoor.ambient", "batch.copy", "batch.scale", "decal.position", "decal.turn.none", "decal.flat", "decal.opacity", "light.position", "focus", "transition.fade",
        "transition.dissolve", "depth.fade",
    };

    private static readonly string[] LastWhole = new string[]
    {
        "camera.view", "camera.position", "lens.height.zero", "lens.angle", "mood.exposure", "mood.sun.nowhere", "mood.fog",
    };

    // The most a channel differs between two frames of the same yard, as the fog's light settles.
    private const int Noise = 4;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();
    private Renderer? _renderer;
    private int _row;
    private int _fog;
    private int _room;
    private int _batch;
    private int _decal;

    public void Dispose()
    {
        _builder.Dispose();
    }

    // One yard for all the doors: a renderer of its own for each would compile every shader again.
    [Fact]
    public void AnOddNumberForAFrameIsToldAndLeavesTheFramesAfterAsTheyWere()
    {
        Renderer renderer = BuildYard();
        uint[] before = _builder.RenderFrames(4);
        for (int i = 0; i < Doors.Length; i++)
        {
            string door = Doors[i];
            Action restore = Spoil(door);

            Action draw = () => _builder.Render();

            draw.Should().NotThrow(door);
            renderer.Context.Odd.Total.Should().BeGreaterThan(0, "the frame counts what it could not take: {0}", door);
            restore();
            uint[] after = _builder.RenderFrames(6);
            Worst(after, before).Should().BeLessThanOrEqualTo(Noise, "nothing of the odd frame stays in the fog's light or anywhere else: {0}", door);
            renderer.Context.Odd.Total.Should().Be(0, door);
            _builder.CountLogged(LogLevel.Warning, Told).Should().Be(i + 1, door);
        }
    }

    [Fact]
    public void DrawsThroughTheLastWholeCameraAndMood()
    {
        BuildYard();
        uint[] before = _builder.RenderFrames(4);
        foreach (string door in LastWhole)
        {
            Action restore = Spoil(door);

            uint[] odd = _builder.RenderFrames(3);

            Worst(odd, before).Should().BeLessThanOrEqualTo(Noise, "the picture stays as the last whole camera and mood drew it: {0}", door);
            restore();
            _builder.RenderFrames(2);
        }
    }

    [Fact]
    public void ClearsThePictureWhileNoCameraWasEverWhole()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        CameraSetup good = _builder.Scene.Cameras[0];
        _builder.Scene.Cameras[0] = new CameraSetup(good.Projection, good.View, new Vector3(float.NaN, 0, 0));

        uint[] cleared = _builder.Render();
        _builder.Scene.Cameras[0] = good;
        uint[] drawn = _builder.Render();

        renderer.Context.Odd.Cameras.Should().Be(0);
        int middle = RendererTestsBuilder.Size / 2;
        uint clearedMiddle = RendererTestsBuilder.Pixel(cleared, middle, middle);
        uint clearedCorner = RendererTestsBuilder.Pixel(cleared, 1, 1);
        clearedMiddle.Should().Be(clearedCorner, "nothing was drawn through a camera that is not whole");
        uint drawnMiddle = RendererTestsBuilder.Pixel(drawn, middle, middle);
        RendererTestsBuilder.Red(drawnMiddle).Should().BeGreaterThan(RendererTestsBuilder.Red(clearedMiddle) + 20, "the whole camera sees the floor");
        _builder.CountLogged(LogLevel.Warning, Told).Should().Be(1);
    }

    [Fact]
    public void TellsOnceUntilAFrameComesWithoutAny()
    {
        Renderer renderer = BuildYard();
        _builder.Render();

        renderer.Mood.Exposure = float.NaN;
        _builder.RenderFrames(3);
        int during = _builder.CountLogged(LogLevel.Warning, Told);
        renderer.Mood.Exposure = 1;
        _builder.Render();
        renderer.Mood.Exposure = float.NegativeInfinity;
        _builder.RenderFrames(2);

        during.Should().Be(1, "three odd frames in a row are told once");
        _builder.CountLogged(LogLevel.Warning, Told).Should().Be(2, "a whole frame came between");
        _builder.CountLogged(LogLevel.Warning, "1 mood").Should().Be(2, "the line names what was odd");
    }

    [Theory]
    [InlineData("world")]
    [InlineData("ball")]
    public void LeavesOutAMeshRowWithANumberThatIsNotFiniteAndDrawsTheOthers(string part)
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int left = _builder.Place(floor, 1, new Vector3(-1, 0, 0));
        _builder.Place(floor, 2, new Vector3(1, 0, 0));
        uint[] both = _builder.Render();
        if (part == "world")
        {
            _builder.Scene.Meshes.World[left].M22 = float.NaN;
        }
        else
        {
            _builder.Scene.Meshes.BoundsZ[left] = float.PositiveInfinity;
        }

        uint[] one = _builder.Render();

        int middle = RendererTestsBuilder.Size / 2;
        int leftBoth = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(both, 16, middle));
        int leftOne = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(one, 16, middle));
        int rightBoth = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(both, 48, middle));
        int rightOne = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(one, 48, middle));
        leftBoth.Should().BeGreaterThan(60);
        leftOne.Should().BeLessThan(leftBoth - 30, "the odd row is left out");
        Math.Abs(rightOne - rightBoth).Should().BeLessThanOrEqualTo(Noise, "the whole row is drawn and lit as before");
        renderer.Context.Odd.Meshes.Should().Be(1);
    }

    [Fact]
    public void KeepsAMeshRowWithANumberThatIsNotFiniteOutOfTheRays()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int odd = _builder.Place(floor, 2, new Vector3(0, 0.5f, 0), 0.25f);
        uint[] before = _builder.RenderFrames(4);
        Matrix4x4 good = _builder.Scene.Meshes.World[odd];

        _builder.Scene.Meshes.World[odd].M43 = float.NaN;
        Action draw = () => _builder.RenderFrames(2);

        draw.Should().NotThrow();
        renderer.Context.Odd.Meshes.Should().Be(1);
        _builder.Scene.Meshes.World[odd] = good;
        uint[] after = _builder.RenderFrames(8);
        Worst(after, before).Should().BeLessThanOrEqualTo(Noise * 2, "the row is back in the picture and its shadow settles again");
    }

    [Fact]
    public void DrawsNoOutlineThatIsNotFinite()
    {
        _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        uint[] plain = _builder.Render();

        _builder.Scene.Meshes.Outline[row] = new Vector4(float.NaN, 0, 0, 1);
        uint[] odd = _builder.Render();
        _builder.Scene.Meshes.Outline[row] = new Vector4(1, 0, 0, 1);
        uint[] outlined = _builder.Render();

        Worst(odd, plain).Should().BeLessThanOrEqualTo(Noise, "the row is drawn without a line");
        Worst(outlined, plain).Should().BeGreaterThan(100, "a whole outline draws its line");
    }

    [Fact]
    public void DrawsAWholeFrameLikeTheLastWithoutAllocating()
    {
        BuildYard();
        _builder.RenderFrames(4);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0, "the checks of a whole frame allocate nothing");
    }

    // A floor with a decal under a shadowed lamp, a fog volume, a room, a batch of two copies, the sky and a focus, in the mood's fog and haze.
    private Renderer BuildYard()
    {
        Renderer renderer = _builder.Build();
        renderer.Sky = true;
        renderer.Mood.FogDensity = 0.02f;
        renderer.Mood.HazeDensity = 0.02f;
        renderer.Mood.Bloom = 0.2f;
        renderer.Mood.BeamIntensity = 0.3f;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _row = _builder.Place(floor, 1, Vector3.Zero);
        PointLight lamp = PointLight.Default();
        lamp.Range = 3;
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0.3f, 1, 0), lamp);
        FogVolume mist = FogVolume.Default();
        _fog = _builder.Scene.FogVolumes.Add(Vector3.Zero, Quaternion.Identity, mist);
        _room = _builder.Scene.Indoors.Add(new Vector3(-1.5f, -0.5f, -1.5f), new Vector3(1.5f, 0.5f, 1.5f), 0.8f, 0.2f);
        Vector3[] spots = new Vector3[] { new Vector3(0.5f, 0.1f, 0.5f), new Vector3(-0.5f, 0.1f, -0.5f) };
        _batch = _builder.AddBatch(floor, 2, 0.2f, spots);
        MaterialHandle stain = _builder.LoadMaterial("Stain.slmat", """{ "parameters": { "tint": [1, 0.85, 0.85] } }""");
        _decal = _builder.Scene.Decals.Add(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2), Vector3.One, stain);
        _builder.Scene.HasSky = true;
        renderer.Focus = Vector3.Zero;
        _renderer = renderer;
        return renderer;
    }

    // Writes a number the picture cannot take at the door named, and returns what puts the whole number back.
    private Action Spoil(string door)
    {
        Renderer renderer = _renderer!;
        RenderScene scene = _builder.Scene;
        LightingMood mood = renderer.Mood;
        float none = float.NaN;
        CameraSetup camera = scene.Cameras[0];
        CameraProjection lens = camera.Projection;
        Action restoreCamera = () => scene.Cameras[0] = camera;
        int row = _row;
        int fog = _fog;
        int room = _room;
        int batch = _batch;
        int decal = _decal;
        Action restoreDecal = () => scene.Decals.Place(decal, Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2), Vector3.One);
        switch (door)
        {
            case "mesh.world":
                {
                    Matrix4x4 world = scene.Meshes.World[row];
                    scene.Meshes.World[row].M41 = none;
                    return () => scene.Meshes.World[row] = world;
                }

            case "mesh.bounds":
                scene.Meshes.BoundsX[row] = none;
                return () => scene.Meshes.BoundsX[row] = 0;
            case "mesh.radius.nan":
            case "mesh.radius.infinite":
                {
                    float radius = scene.Meshes.BoundsRadius[row];
                    scene.Meshes.BoundsRadius[row] = float.PositiveInfinity;
                    if (door == "mesh.radius.nan")
                    {
                        scene.Meshes.BoundsRadius[row] = none;
                    }

                    return () => scene.Meshes.BoundsRadius[row] = radius;
                }

            case "camera.view":
                {
                    Matrix4x4 view = camera.View;
                    view.M22 = none;
                    scene.Cameras[0] = new CameraSetup(lens, view, camera.Position);
                    return restoreCamera;
                }

            case "camera.position":
                scene.Cameras[0] = new CameraSetup(lens, camera.View, new Vector3(none, 0, 0));
                return restoreCamera;
            case "lens.height":
                lens.OrthographicHeight = none;
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.height.zero":
                lens.OrthographicHeight = 0;
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.near":
                lens.NearPlane = none;
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.far.before.near":
                lens.FarPlane = 0;
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.angle":
                lens = CameraProjection.Perspective(none, 0.1f, 50);
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.angle.flat":
                lens = CameraProjection.Perspective(180, 0.1f, 50);
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "lens.near.zero":
                lens = CameraProjection.Perspective(60, 0, 50);
                scene.Cameras[0] = new CameraSetup(lens, camera.View, camera.Position);
                return restoreCamera;
            case "mood.exposure":
                mood.Exposure = none;
                return () => mood.Exposure = 1;
            case "mood.sun.direction":
            case "mood.sun.nowhere":
                {
                    Vector3 direction = mood.SunDirection;
                    mood.SunDirection = Vector3.Zero;
                    if (door == "mood.sun.direction")
                    {
                        mood.SunDirection = new Vector3(none, -1, 0);
                    }

                    return () => mood.SunDirection = direction;
                }

            case "mood.moon.nowhere":
                {
                    Vector3 direction = mood.MoonDirection;
                    mood.MoonDirection = Vector3.Zero;
                    return () => mood.MoonDirection = direction;
                }

            case "mood.ambient":
                {
                    float ambient = mood.Ambient;
                    mood.Ambient = none;
                    return () => mood.Ambient = ambient;
                }

            case "mood.fog":
                mood.FogDensity = none;
                return () => mood.FogDensity = 0.02f;
            case "mood.fog.wind":
                {
                    float speed = mood.FogWindSpeed;
                    mood.FogWindSpeed = none;
                    return () => mood.FogWindSpeed = speed;
                }

            case "mood.sun.infinite":
                mood.SunIntensity = float.PositiveInfinity;
                return () => mood.SunIntensity = 1;
            case "mood.haze":
                mood.HazeDensity = none;
                return () => mood.HazeDensity = 0.02f;
            case "fog.position":
                scene.FogVolumes.Position[fog] = new Vector3(none, 0, 0);
                return () => scene.FogVolumes.Position[fog] = Vector3.Zero;
            case "fog.size":
                {
                    Vector3 size = scene.FogVolumes.Volume[fog].Size;
                    scene.FogVolumes.Volume[fog].Size = new Vector3(none, 1, 1);
                    return () => scene.FogVolumes.Volume[fog].Size = size;
                }

            case "fog.density":
                {
                    float density = scene.FogVolumes.Volume[fog].Density;
                    scene.FogVolumes.Volume[fog].Density = none;
                    return () => scene.FogVolumes.Volume[fog].Density = density;
                }

            case "fog.turn":
                scene.FogVolumes.Rotation[fog] = new Quaternion(none, 0, 0, 1);
                return () => scene.FogVolumes.Rotation[fog] = Quaternion.Identity;
            case "fog.turn.none":
                scene.FogVolumes.Rotation[fog] = new Quaternion(0, 0, 0, 0);
                return () => scene.FogVolumes.Rotation[fog] = Quaternion.Identity;
            case "indoor.min":
                {
                    Vector3 min = scene.Indoors.Min[room];
                    scene.Indoors.Min[room] = new Vector3(none, 0, 0);
                    return () => scene.Indoors.Min[room] = min;
                }

            case "indoor.ambient":
                scene.Indoors.Ambient[room] = none;
                return () => scene.Indoors.Ambient[room] = 0.8f;
            case "batch.copy":
                {
                    Instance copy = scene.InstanceBatches.Copies[batch][0];
                    scene.InstanceBatches.Copies[batch][0] = new Instance(new Vector3(none, 0, 0), 0, 0, 0, 0);
                    scene.InstanceBatches.Version[batch]++;
                    return () =>
                    {
                        scene.InstanceBatches.Copies[batch][0] = copy;
                        scene.InstanceBatches.Version[batch]++;
                    };
                }

            case "batch.scale":
                scene.InstanceBatches.MinScale[batch] = none;
                return () => scene.InstanceBatches.MinScale[batch] = 0.2f;
            case "decal.position":
                scene.Decals.Z[decal] = none;
                return restoreDecal;
            case "decal.turn.none":
                scene.Decals.Rotation[decal] = default;
                return restoreDecal;
            case "decal.flat":
                scene.Decals.Size[decal].Z = 0;
                return restoreDecal;
            case "decal.opacity":
                scene.Decals.Opacity[decal] = none;
                return () => scene.Decals.Opacity[decal] = 1;
            case "light.position":
                {
                    float x = scene.PointLights.X[0];
                    scene.PointLights.X[0] = none;
                    return () => scene.PointLights.X[0] = x;
                }

            case "focus":
                renderer.Focus = new Vector3(none, 0, 0);
                return () => renderer.Focus = Vector3.Zero;
            case "transition.fade":
                renderer.Transition.Fade = none;
                return () => renderer.Transition.Fade = 0;
            case "transition.dissolve":
                renderer.Transition.Dissolve = none;
                return () => renderer.Transition.Dissolve = 0;
            case "depth.fade":
                renderer.DepthFade = new DepthFade(none, 6, 0.5f, 0.2f, 2, 20, 0.5f);
                return () => renderer.DepthFade = null;
            default:
                throw new ArgumentException("No door is named " + door + ".", nameof(door));
        }
    }

    private static int Worst(uint[] pixels, uint[] reference)
    {
        int worst = 0;
        for (int index = 0; index < pixels.Length; index++)
        {
            int red = Math.Abs(RendererTestsBuilder.Red(pixels[index]) - RendererTestsBuilder.Red(reference[index]));
            int green = Math.Abs(RendererTestsBuilder.Green(pixels[index]) - RendererTestsBuilder.Green(reference[index]));
            int blue = Math.Abs(RendererTestsBuilder.Blue(pixels[index]) - RendererTestsBuilder.Blue(reference[index]));
            int most = Math.Max(red, Math.Max(green, blue));
            worst = Math.Max(worst, most);
        }

        return worst;
    }
}

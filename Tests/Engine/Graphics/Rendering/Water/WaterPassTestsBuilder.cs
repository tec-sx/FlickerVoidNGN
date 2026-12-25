using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Rendering.Water;

/// <summary>
/// Builds a renderer drawing water and plain boxes into a 256 by 144 target, seen straight down from 20 units up unless a test looks
/// elsewhere; it traces no rays unless asked. Disposing it fails the test on any error the device logged, validation's included.
/// </summary>
internal sealed class WaterPassTestsBuilder : IDisposable
{
    public const int Width = 256;
    public const int Height = 144;

    private readonly GraphicsManagerTestsBuilder _graphics = new GraphicsManagerTestsBuilder();
    private GraphicsManager? _manager;
    private Renderer? _renderer;
    private GpuTexture? _target;
    private CommandList? _commands;
    private int _meshes;

    public RenderScene Scene { get; } = new RenderScene();

    public LightingMood Mood { get; } = new LightingMood();

    /// <summary>A look with nothing but clear water: no waves, no foam, no colour of its own.</summary>
    public static WaterLookValues Clear
    {
        get
        {
            WaterLookValues look = new WaterLookValues();
            look.Reflection = 1;
            look.Gloss = 0.9f;
            look.DetailScale = 1.5f;
            look.FoamScale = 2;
            look.FoamLife = 5;
            look.FoamColor = new Vector3(0.9f);
            look.CausticDepth = 4;
            look.DampDepth = 1;
            look.Paint = 1;
            return look;
        }
    }

    /// <summary>A calm lake's absorption, colour and murk.</summary>
    public static WaterLookValues Lake
    {
        get
        {
            WaterLookValues look = Clear;
            look.Absorption = new Vector3(0.45f, 0.09f, 0.06f);
            look.Scatter = new Vector3(0.02f, 0.09f, 0.10f);
            look.Murk = 0.25f;
            return look;
        }
    }

    /// <summary>One wave running along -Z, so long and so high, that gathers the water at its crests as far as it can.</summary>
    public static WaterWaves OneWave(float length, float amplitude, float frequency)
    {
        float number = MathF.Tau / length;
        WaterWaves waves = new WaterWaves();
        waves.DirectionZ = waves.DirectionZ.WithElement(0, -1);
        waves.Number = Vector256<float>.One.WithElement(0, number);
        waves.Frequency = waves.Frequency.WithElement(0, frequency);
        waves.Amplitude = waves.Amplitude.WithElement(0, amplitude);
        waves.Steepness = waves.Steepness.WithElement(0, 1 / (number * amplitude));
        waves.Geometric = Vector256<float>.One;
        return waves;
    }

    public Renderer Build()
    {
        _manager = _graphics.Build();
        _renderer = _manager.CreateRenderer(PixelFormat.Rgba8UNorm);
        _renderer.RayTracing = false;
        _renderer.Sky = true;
        _renderer.Mood = Mood;
        Mood.SunDirection = Vector3.Normalize(new Vector3(0.2f, -1, -0.1f));
        TextureDescription description = new TextureDescription(Width, Height, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        description.Name = "Water test target";
        _target = _manager.Device.CreateTexture(description);
        _commands = _manager.Device.CreateCommandList();
        LookDown();
        return _renderer;
    }

    /// <summary>Has the renderer trace rays, skipping the test where the device has no ray queries.</summary>
    public void TraceRays()
    {
        if ((_manager!.Device.Features & GraphicsFeatures.RayQueries) == 0)
        {
            Assert.Skip("The device has no ray queries.");
        }

        _renderer!.RayTracing = true;
    }

    /// <summary>Straight down, 9 units from the picture's top to its bottom and 16 across, -Z at the top.</summary>
    public void LookDown()
    {
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        CameraProjection lens = CameraProjection.Orthographic(9, 0.1f, 60);
        CameraSetup camera = CameraSetup.FromPose(lens, new Vector3(0, 20, 0), down);
        Scene.CameraCount = 0;
        Scene.AddCamera(camera);
    }

    /// <summary>From a point along -Z through a 60 degree lens, tipped down by so many degrees.</summary>
    public void LookFrom(Vector3 position, float down)
    {
        Quaternion tipped = Quaternion.CreateFromAxisAngle(Vector3.UnitX, float.DegreesToRadians(-down));
        CameraProjection lens = CameraProjection.Perspective(60, 0.05f, 400);
        CameraSetup camera = CameraSetup.FromPose(lens, position, tipped);
        Scene.CameraCount = 0;
        Scene.AddCamera(camera);
    }

    /// <summary>A plain box of one colour.</summary>
    public void AddBox(Vector3 min, Vector3 max, Vector3 color)
    {
        Vector3[] positions = new Vector3[24];
        VertexAttributes[] attributes = new VertexAttributes[24];
        uint[] indices = new uint[36];
        for (int face = 0; face < 6; face++)
        {
            float side = (face % 2) == 0 ? 1 : -1;
            Vector3 normal = Vector3.Zero;
            normal[face / 2] = side;
            Vector3 across = (face / 2) == 1 ? Vector3.UnitX : Vector3.UnitY;
            Vector3 along = Vector3.Cross(normal, across);
            for (int corner = 0; corner < 4; corner++)
            {
                float u = (corner == 1 || corner == 2) ? 1 : -1;
                float v = corner >= 2 ? 1 : -1;
                Vector3 unit = normal + (across * u) + (along * v);
                positions[(face * 4) + corner] = Vector3.Lerp(min, max, 0.5f) + (unit * (max - min) * 0.5f);
                attributes[(face * 4) + corner] = new VertexAttributes(normal, new Vector2(u, v));
            }

            // Clockwise from outside, as the corners run round the normal against the clock.
            uint first = (uint)(face * 4);
            uint[] corners = new uint[] { 0, 2, 1, 0, 3, 2 };
            for (int index = 0; index < 6; index++)
            {
                indices[(face * 6) + index] = first + corners[index];
            }
        }

        MeshPart part = new MeshPart(0, 36, 0, 24);
        part.BaseColor = new Vector4(color, 1);
        MeshHandle mesh = AddMesh(positions, attributes, indices, part);
        BoundingSphere bounds = _manager!.Meshes.GetBounds(mesh);
        Scene.Meshes.Add(Scene.Meshes.Count + 1, Matrix4x4.Identity, mesh, bounds);
    }

    /// <summary>A pane of green bottle glass.</summary>
    public void AddGlass(Vector3 min, Vector3 max)
    {
        AddBox(min, max, Vector3.One);
        MaterialHandle bottle = _graphics.Resources.Load<Material>("Engine/Rendering/Materials/Bottle.slmat").Handle;
        Scene.Meshes.SetMaterials(Scene.Meshes.Count - 1, new MaterialHandle[] { bottle });
    }

    /// <summary>A flat lake round the origin, so wide on both sides, of cells of the size given, and returns its row.</summary>
    public int AddLake(float level, float halfSize, float cell, in WaterLookValues look)
    {
        int cells = (int)MathF.Ceiling(2 * halfSize / cell);
        Vector3[] positions = new Vector3[(cells + 1) * (cells + 1)];
        VertexAttributes[] attributes = new VertexAttributes[positions.Length];
        uint[] indices = new uint[cells * cells * 6];
        for (int z = 0; z <= cells; z++)
        {
            for (int x = 0; x <= cells; x++)
            {
                Vector2 share = new Vector2(x, z) / cells;
                int vertex = (z * (cells + 1)) + x;
                positions[vertex] = new Vector3(((share.X * 2) - 1) * halfSize, 0, ((share.Y * 2) - 1) * halfSize);
                attributes[vertex] = new VertexAttributes(Vector3.Zero, share);
            }
        }

        int at = 0;
        for (int z = 0; z < cells; z++)
        {
            for (int x = 0; x < cells; x++)
            {
                uint corner = (uint)((z * (cells + 1)) + x);
                uint below = corner + (uint)cells + 1;
                uint[] two = new uint[] { corner, corner + 1, below + 1, corner, below + 1, below };
                two.CopyTo(indices, at);
                at += 6;
            }
        }

        MeshHandle mesh = AddMesh(positions, attributes, indices, new MeshPart(0, indices.Length, 0, positions.Length));
        Vector3 reach = new Vector3(halfSize, 4, halfSize);
        Vector3 middle = new Vector3(0, level, 0);
        int row = Scene.Waters.Add(WaterSurfaceType.Sheet, mesh, new Bounds(middle - reach, middle + reach));
        Scene.Waters.Level[row] = level;
        Scene.Waters.Look[row] = look;
        return row;
    }

    /// <summary>A map of texels from left to right: the velocity on x and z, the foam and the depth.</summary>
    public TextureHandle AddMap(params Vector4[] texels)
    {
        Half[] halves = new Half[texels.Length * 4];
        for (int index = 0; index < halves.Length; index++)
        {
            halves[index] = (Half)texels[index / 4][index % 4];
        }

        TextureDescription description = new TextureDescription(texels.Length, 1, PixelFormat.Rgba16Float, TextureUsage.ShaderRead);
        GpuTexture map = _manager!.Device.CreateTexture(description, MemoryMarshal.AsBytes<Half>(halves));
        _meshes++;
        return _manager.Textures.Add("Water test map " + _meshes, map).Handle;
    }

    /// <summary>Draws the scene, waits for the GPU and reads the picture back, a row after another from the top.</summary>
    public uint[] Render()
    {
        CommandList commands = _commands!;
        commands.Begin();
        _renderer!.Render(commands, Scene, _target!);
        commands.End();
        _manager!.Device.Submit(commands);
        _manager.Device.WaitIdle();
        return GraphicsDeviceTestsBuilder.ReadPixels(_manager.Device, _target!);
    }

    /// <summary>The least bytes a few frames allocated as they were recorded.</summary>
    public long MeasureRender()
    {
        CommandList commands = _commands!;
        long least = long.MaxValue;
        for (int i = 0; i < 4 && least > 0; i++)
        {
            commands.Begin();
            long before = GC.GetAllocatedBytesForCurrentThread();
            _renderer!.Render(commands, Scene, _target!);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            commands.End();
            _manager!.Device.Submit(commands);
            _manager.Device.WaitIdle();
        }

        return least;
    }

    /// <summary>The mean colour, 0 to 1 a channel, of the pixels round a place given as shares of the picture from its top left.</summary>
    public static Vector3 ColorAt(uint[] pixels, float x, float y, int reach = 2)
    {
        int middleX = (int)(x * (Width - 1));
        int middleY = (int)(y * (Height - 1));
        Vector3 sum = Vector3.Zero;
        int count = 0;
        for (int row = Math.Max(middleY - reach, 0); row <= Math.Min(middleY + reach, Height - 1); row++)
        {
            for (int column = Math.Max(middleX - reach, 0); column <= Math.Min(middleX + reach, Width - 1); column++)
            {
                sum += ColorOf(pixels[(row * Width) + column]);
                count++;
            }
        }

        return sum / count;
    }

    public static Vector3 ColorOf(uint pixel)
    {
        return new Vector3(pixel & 0xFF, (pixel >> 8) & 0xFF, (pixel >> 16) & 0xFF) / 255;
    }

    /// <summary>How far the light of a part of the picture spreads round its mean, given as shares of the picture.</summary>
    public static float SpreadOf(uint[] pixels, float left, float top, float right, float bottom)
    {
        double sum = 0;
        double squares = 0;
        int count = 0;
        for (int y = (int)(top * Height); y < (int)(bottom * Height); y++)
        {
            for (int x = (int)(left * Width); x < (int)(right * Width); x++)
            {
                double light = LightOf(ColorOf(pixels[(y * Width) + x]));
                sum += light;
                squares += light * light;
                count++;
            }
        }

        double mean = sum / count;
        return (float)Math.Sqrt(Math.Max((squares / count) - (mean * mean), 0));
    }

    public static float LightOf(Vector3 color)
    {
        return Vector3.Dot(color, new Vector3(0.2126f, 0.7152f, 0.0722f));
    }

    public void Dispose()
    {
        if (_commands != null)
        {
            _commands.Dispose();
        }

        if (_target != null)
        {
            _target.Dispose();
        }

        if (_renderer != null)
        {
            _renderer.Dispose();
        }

        _graphics.Dispose();
    }

    private MeshHandle AddMesh(Vector3[] positions, VertexAttributes[] attributes, uint[] indices, MeshPart part)
    {
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = new MeshPart[] { part };
        _meshes++;
        Mesh mesh = _manager!.Meshes.Add("Water test " + _meshes, data);
        return mesh.Handle;
    }
}

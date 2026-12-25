using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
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
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>
/// Builds a renderer drawing into a 64 by 64 target, with a scene whose camera looks straight down from 10 units up, orthographic
/// and 4 units across, so the 2 unit floor it can add fills the middle half of the picture; the renderer traces no rays unless a
/// test asks it to. Disposing it fails the test on any error the device logged, validation's included.
/// </summary>
internal sealed class RendererTestsBuilder : IDisposable
{
    public const int Size = 64;

    private static readonly Vector3[] FloorCorners = new Vector3[]
    {
        new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1),
    };

    // Clockwise seen from above, where the camera looks from.
    private static readonly uint[] FloorIndices = new uint[] { 0, 1, 2, 0, 2, 3 };

    private readonly GraphicsManagerTestsBuilder _graphics = new GraphicsManagerTestsBuilder();
    private GraphicsManager? _manager;
    private Renderer? _renderer;
    private GpuTexture? _target;
    private CommandList? _commands;

    public RenderScene Scene { get; } = new RenderScene();

    public ResourceManager Resources
    {
        get
        {
            return _graphics.Resources;
        }
    }

    public GraphicsManager Graphics
    {
        get { return _manager!; }
    }

    public CameraProjection Lens { get; set; } = CameraProjection.Orthographic(4, 0.1f, 50);

    /// <summary>Has upscalers stand in for DLSS where the device has none, filling the output from the nearest drawn pixel.</summary>
    public RendererTestsBuilder WithStandInUpscaler()
    {
        _graphics.WithStandInUpscaler();
        return this;
    }

    /// <summary>Makes the device as a GPU that draws no targets of four samples a pixel.</summary>
    public RendererTestsBuilder WithoutFourSamples()
    {
        _graphics.Without(GraphicsFeatures.FourSamples);
        return this;
    }

    /// <summary>How many lines of that level or above hold the text.</summary>
    public int CountLogged(LogLevel level, string text)
    {
        return _graphics.CountLogged(level, text);
    }

    /// <summary>An error line holding the text is what the test is about, and does not fail it.</summary>
    public void ExpectError(string text)
    {
        _graphics.ExpectError(text);
    }

    public Renderer Build()
    {
        return Build(PixelFormat.Rgba8UNorm);
    }

    /// <summary>The renderer of a display's target, whose bytes are sRGB steps.</summary>
    public Renderer BuildSrgb()
    {
        return Build(PixelFormat.Rgba8UNormSrgb);
    }

    private Renderer Build(PixelFormat format)
    {
        _manager = _graphics.Build();
        _renderer = _manager.CreateRenderer(format);
        _renderer.RayTracing = false;
        TextureDescription description = new TextureDescription(Size, Size, format, TextureUsage.RenderTarget | TextureUsage.CopySource);
        description.Name = "Renderer test target";
        _target = _manager.Device.CreateTexture(description);
        _commands = _manager.Device.CreateCommandList();
        LightingMood mood = new LightingMood();
        mood.SunDirection = -Vector3.UnitY;
        _renderer.Mood = mood;
        AddCamera();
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

    /// <summary>Draws the scene that many times, as the traced shadows settle over frames, and returns the last frame's pixels.</summary>
    public uint[] RenderFrames(int frames)
    {
        uint[] pixels = Render();
        for (int frame = 1; frame < frames; frame++)
        {
            pixels = Render();
        }

        return pixels;
    }

    /// <summary>Points the scene's camera straight down at the floor from 10 units up.</summary>
    public void AddCamera()
    {
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        CameraSetup camera = CameraSetup.FromPose(Lens, new Vector3(0, 10, 0), down);
        Scene.CameraCount = 0;
        Scene.AddCamera(camera);
    }

    /// <summary>Points the scene's camera level along -Z through a 90 degree lens, so the upper half sees sky and the lower ground.</summary>
    public void LookAhead()
    {
        CameraProjection lens = CameraProjection.Perspective(90, 0.1f, 50);
        CameraSetup camera = CameraSetup.FromPose(lens, new Vector3(0, 1, 0), Quaternion.Identity);
        Scene.CameraCount = 0;
        Scene.AddCamera(camera);
    }

    /// <summary>A floor 2 units square, facing up, as one part, or as two levels of detail that each draw one part of it.</summary>
    public MeshHandle AddFloorMesh(string name, bool twoLevels)
    {
        return AddFloorMesh(name, twoLevels, Vector4.One);
    }

    /// <summary>The 2 unit floor as one part of that base colour.</summary>
    public MeshHandle AddFloorMesh(string name, Vector4 baseColor)
    {
        return AddFloorMesh(name, false, baseColor);
    }

    private MeshHandle AddFloorMesh(string name, bool twoLevels, Vector4 baseColor)
    {
        MeshData data = MakeFloor(twoLevels, baseColor);
        Mesh mesh = Graphics.Meshes.Add(name, data);
        return mesh.Handle;
    }

    /// <summary>The data of <see cref="AddFloorMesh(string, Vector4)"/>'s mesh.</summary>
    public static MeshData MakeFloor(bool twoLevels, Vector4 baseColor)
    {
        VertexAttributes[] attributes = new VertexAttributes[8];
        Vector3[] positions = new Vector3[8];
        uint[] indices = new uint[12];
        for (int corner = 0; corner < 8; corner++)
        {
            positions[corner] = FloorCorners[corner % 4];
            Vector2 uv = new Vector2((positions[corner].X + 1) / 2, (positions[corner].Z + 1) / 2);
            attributes[corner] = new VertexAttributes(Vector3.UnitY, uv);
        }

        for (int index = 0; index < 12; index++)
        {
            uint offset = 0;
            if (index >= 6)
            {
                offset = 4;
            }

            indices[index] = FloorIndices[index % 6] + offset;
        }

        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4), new MeshPart(6, 6, 4, 4) };
        parts[0].BaseColor = baseColor;
        parts[1].BaseColor = baseColor;
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = parts;
        if (twoLevels)
        {
            data.LevelParts = new int[] { 0, 1 };
            data.LevelStarts = new int[] { 0, 1, 2 };
        }
        else
        {
            data.Parts = new MeshPart[] { parts[0] };
        }

        return data;
    }

    /// <summary>Adds the 2 unit floor, facing up, to the model as a part of its own, and returns the part.</summary>
    public static ModelFileWriter.Part AddFloor(ModelFileWriter model)
    {
        return model.Add(FloorCorners, FloorIndices);
    }

    /// <summary>A texture of one colour, two pixels square, written as its built file and loaded through the Resource Manager.</summary>
    public TextureHandle LoadTexture(string name, byte red, byte green, byte blue)
    {
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        for (int i = 0; i + 3 < pixels.Length; i += 4)
        {
            pixels[i] = red;
            pixels[i + 1] = green;
            pixels[i + 2] = blue;
            pixels[i + 3] = 255;
        }

        byte[] bytes = DdsFile.Write(description, pixels);
        _graphics.Files.Add(name, bytes);
        Texture texture = _graphics.Resources.Load<Texture>(name);
        return texture.Handle;
    }

    /// <summary>Writes a picture's built file, a colour a texel as RGBA bytes packed in a uint, for materials to name.</summary>
    public void AddPicture(string name, int width, int height, uint[] colors)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        ReadOnlySpan<byte> pixels = MemoryMarshal.AsBytes(new ReadOnlySpan<uint>(colors));
        byte[] bytes = DdsFile.Write(description, pixels);
        _graphics.Files.Add(name, bytes);
    }

    /// <summary>Writes the built relief of a square picture, a height a texel, with its smaller levels.</summary>
    public void AddRelief(string name, int size, byte[] heights)
    {
        TextureDescription description = new TextureDescription(size, size, PixelFormat.R8UNorm, TextureUsage.ShaderRead);
        List<byte> levels = new List<byte>(heights);
        byte[] level = heights;
        int count = 1;
        for (int width = size / 2; width > 0; width /= 2)
        {
            byte[] smaller = new byte[width * width];
            for (int texel = 0; texel < smaller.Length; texel++)
            {
                int at = ((texel / width) * width * 4) + ((texel % width) * 2);
                int sum = level[at] + level[at + 1] + level[at + (width * 2)] + level[at + (width * 2) + 1];
                smaller[texel] = (byte)(sum / 4);
            }

            levels.AddRange(smaller);
            level = smaller;
            count++;
        }

        description.MipLevels = count;
        byte[] bytes = DdsFile.Write(description, levels.ToArray());
        _graphics.Files.Add(name, bytes);
    }

    /// <summary>Writes a material's file and loads it.</summary>
    public MaterialHandle LoadMaterial(string name, string json)
    {
        _graphics.Files.Add(name, json);
        return _graphics.Resources.Load<Material>(name).Handle;
    }

    /// <summary>Writes the model as its built file and loads it through the Resource Manager.</summary>
    public MeshHandle LoadModel(string name, ModelFileWriter model)
    {
        byte[] bytes = model.Write();
        _graphics.Files.Add(name + ".slmodel", bytes);
        Mesh mesh = _graphics.Resources.Load<Mesh>(name + ".slmodel");
        return mesh.Handle;
    }

    /// <summary>Places the mesh in the scene with its table's bounds, and returns its row.</summary>
    public int Place(MeshHandle mesh, int id, Vector3 position)
    {
        Matrix4x4 world = Matrix4x4.CreateTranslation(position);
        BoundingSphere local = Graphics.Meshes.GetBounds(mesh);
        BoundingSphere bounds = local.Transform(world);
        return Scene.Meshes.Add(id, world, mesh, bounds);
    }

    /// <summary>Places the mesh scaled about its origin, then moved, and returns its row.</summary>
    public int Place(MeshHandle mesh, int id, Vector3 position, float scale)
    {
        Matrix4x4 sized = Matrix4x4.CreateScale(scale);
        Matrix4x4 moved = Matrix4x4.CreateTranslation(position);
        Matrix4x4 world = sized * moved;
        BoundingSphere local = Graphics.Meshes.GetBounds(mesh);
        BoundingSphere bounds = local.Transform(world);
        return Scene.Meshes.Add(id, world, mesh, bounds);
    }

    /// <summary>Places the mesh where the world matrix puts it, and returns its row.</summary>
    public int Place(MeshHandle mesh, int id, in Matrix4x4 world)
    {
        BoundingSphere local = Graphics.Meshes.GetBounds(mesh);
        BoundingSphere bounds = local.Transform(world);
        return Scene.Meshes.Add(id, world, mesh, bounds);
    }

    /// <summary>Draws the scene with another renderer of the same graphics into a target of the same size, and reads it back.</summary>
    public uint[] RenderWith(Renderer other)
    {
        CommandList commands = _commands!;
        commands.Begin();
        other.Render(commands, Scene, _target!);
        commands.End();
        Graphics.Device.Submit(commands);
        Graphics.Device.WaitIdle();
        return GraphicsDeviceTestsBuilder.ReadPixels(Graphics.Device, _target!);
    }

    /// <summary>A batch of the mesh with a copy at each position, every copy at the scale given, and returns its row.</summary>
    public int AddBatch(MeshHandle mesh, int id, float scale, Vector3[] positions)
    {
        Instance[] copies = new Instance[positions.Length];
        for (int index = 0; index < positions.Length; index++)
        {
            copies[index] = new Instance(positions[index], 0, 0, 0, 0);
        }

        int row = Scene.InstanceBatches.Add(id, mesh, copies, copies.Length, 1);
        Scene.InstanceBatches.MinScale[row] = scale;
        Scene.InstanceBatches.MaxScale[row] = scale;
        return row;
    }

    /// <summary>
    /// Draws the scene in the one command list every frame reuses, as a frame in flight does, waits for the GPU and reads the target
    /// back, a row after another from the top, as RGBA bytes packed in a uint.
    /// </summary>
    public uint[] Render()
    {
        CommandList commands = _commands!;
        commands.Begin();
        _renderer!.Render(commands, Scene, _target!);
        commands.End();
        Graphics.Device.Submit(commands);
        Graphics.Device.WaitIdle();
        return GraphicsDeviceTestsBuilder.ReadPixels(Graphics.Device, _target!);
    }

    /// <summary>Draws the scene twice into one frame's command list, as two views of one renderer would, and gives what the second threw.</summary>
    public Exception? RenderTwiceInAFrame()
    {
        CommandList commands = _commands!;
        commands.Begin();
        _renderer!.Render(commands, Scene, _target!);
        Exception? thrown = Record.Exception(() => _renderer!.Render(commands, Scene, _target!));
        commands.End();
        Graphics.Device.Submit(commands);
        Graphics.Device.WaitIdle();
        return thrown;
    }

    /// <summary>Draws the scene and returns the bytes the renderer allocated while recording it: the least of a few frames, as <see cref="Allocations"/> says why.</summary>
    public long MeasureRender()
    {
        CommandList commands = _commands!;
        long least = long.MaxValue;
        for (int i = 0; i < 4 && least > 0; i++)
        {
            commands.Begin();
            long before = GC.GetAllocatedBytesForCurrentThread();
            _renderer!.Render(commands, Scene, _target!);
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            least = Math.Min(least, made);
            commands.End();
            Graphics.Device.Submit(commands);
            Graphics.Device.WaitIdle();
        }

        return least;
    }

    public static uint Pixel(uint[] pixels, int x, int y)
    {
        return pixels[(y * Size) + x];
    }

    public static int Red(uint pixel)
    {
        return (int)(pixel & 0xFF);
    }

    public static int Green(uint pixel)
    {
        return (int)((pixel >> 8) & 0xFF);
    }

    public static int Blue(uint pixel)
    {
        return (int)((pixel >> 16) & 0xFF);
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
}

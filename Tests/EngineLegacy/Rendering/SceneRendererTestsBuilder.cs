using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Instancing;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Rendering.Tests.Upscaling;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

using Microsoft.Extensions.Logging;


namespace FlickerVoid.EngineLegacy.Rendering.Tests;

/// <summary>
/// Builds a game with rendering, its models in a temporary content folder, and the scene renderer on a Vulkan device with
/// validation on, set up as the game asks, skipping the test without Vulkan 1.3, or without ray queries when the test needs them.
/// Renders 4x4 frames unless told otherwise; disposing it fails the test on any logged error.
/// </summary>
internal sealed class SceneRendererTestsBuilder : IDisposable
{

    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly string _contentFolder;
    private readonly ContentManager _content;
    private readonly Game _game;
    private readonly SkinPalette _skins = new();
    private readonly Dictionary<string, PosedJoint[]> _poses = [];
    private readonly Dictionary<string, PosedJoint[]> _posed = [];
    private readonly Dictionary<string, Bounds> _skinBounds = [];
    private readonly Dictionary<string, float[]> _morphs = [];
    private readonly Dictionary<string, float[]> _morphed = [];
    private IGraphicsDevice? _device;
    private SceneRenderer? _renderer;
    // One command list for every frame, as a window's are reused, so each frame can read the GPU timers of the one before.
    private ICommandList? _commands;
    private Vector3 _sunDirection = -Vector3.UnitZ;
    private float _ambient = 1;
    private float _fogDensity;
    private Vector3 _fogColor = Vector3.One;
    private float _fogHeight;
    private float _fogHeightFalloff;
    private int _targetSize = 4;
    private LightingMood _mood = new() { AmbientOcclusion = 0, ContactShadowLength = 0, Tonemapper = Tonemapper.None };
    private Action<SceneRenderer>? _configure;
    private GraphicsFeatures _features = GraphicsFeatures.RayQueries;
    private bool _needsRayQueries;
    private bool _rayReconstruction;

    public SceneRendererTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        _game = new Game(_loggerFactory);
        _game.AddRendering();
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
        _content = new ContentManager(_contentFolder);
    }

    /// <summary>Writes a model as the content build leaves one named <paramref name="path"/>: baked, with the .fvmodel extension.</summary>
    public SceneRendererTestsBuilder WithModel(string path, Action<TestModelBuilder> build)
    {
        return WithModelParts(path, build);
    }

    /// <summary>
    /// Writes a model of several parts, in order, each built as <see cref="WithModel"/> builds a model of one, with the morphs
    /// of the part with the most, which every part's morphs are numbered among.
    /// </summary>
    public SceneRendererTestsBuilder WithModelParts(string path, params Action<TestModelBuilder>[] builds)
    {
        List<MeshPart> parts = [];
        IReadOnlyList<string> morphs = [];
        foreach (Action<TestModelBuilder> build in builds)
        {
            TestModelBuilder model = new();
            build(model);
            ModelData built = model.Build();
            parts.AddRange(built.Parts);
            if (built.Morphs.Count > morphs.Count)
            {
                morphs = built.Morphs;
            }
        }

        ModelData data = new(parts) { Morphs = morphs };
        string builtPath = Path.ChangeExtension(path, ".fvmodel");
        string fullPath = Path.Combine(_contentFolder, builtPath);
        using FileStream stream = File.Create(fullPath);
        ModelFile.Write(data, stream);
        return this;
    }

    /// <summary>Reports a content file changed, as the content watcher would.</summary>
    public void NotifyChanged(string path)
    {
        _content.NotifyChanged(path);
    }

    /// <summary>
    /// Writes Rgba8 pixels, top row first, as the content build leaves a texture named <paramref name="path"/>: an sRGB DDS
    /// with the .dds extension, uncompressed so the pixels stay exact.
    /// </summary>
    public SceneRendererTestsBuilder WithTexture(string path, int width, int height, uint[] pixels, PixelFormat format = PixelFormat.Rgba8UNormSrgb, bool mips = false)
    {
        List<byte> data = [.. MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray()];
        int levels = 1;
        uint[] level = pixels;
        int levelWidth = width;
        int levelHeight = height;
        while (mips && (levelWidth > 1 || levelHeight > 1))
        {
            level = HalveLevel(level, levelWidth, levelHeight);
            levelWidth = Math.Max(levelWidth / 2, 1);
            levelHeight = Math.Max(levelHeight / 2, 1);
            data.AddRange(MemoryMarshal.AsBytes(level.AsSpan()).ToArray());
            levels++;
        }

        DdsImage image = new(width, height, format, levels, [.. data]);
        string builtPath = Path.ChangeExtension(path, ".dds");
        string fullPath = Path.Combine(_contentFolder, builtPath);
        using FileStream stream = File.Create(fullPath);
        image.Write(stream);
        return this;
    }

    /// <summary>Writes a text file, such as a material, into the content folder.</summary>
    public SceneRendererTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>Copies a folder of the content the test project's build made, such as its masters, into the content folder.</summary>
    public SceneRendererTestsBuilder WithBuiltContent(string folder)
    {
        string source = Path.Combine(AppContext.BaseDirectory, "Content", folder);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string destination = Path.Combine(_contentFolder, folder, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }

        return this;
    }

    /// <summary>Saves the probes into the content folder.</summary>
    public SceneRendererTestsBuilder WithProbes(string path, IrradianceProbes probes)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        using FileStream stream = File.Create(fullPath);
        probes.Save(stream);
        return this;
    }

    public SceneRendererTestsBuilder WithScene(params string[] entities)
    {
        string json = $$"""{ "entities": [{{string.Join(",", entities)}}] }""";
        SceneData? scene = JsonSerializer.Deserialize(json, RuntimeJsonContext.Default.SceneData);
        _game.Spawner.Spawn(scene!, _game.World);
        return this;
    }

    /// <summary>Adds a component the scene files can't give, such as a tag systems set, to the scene's entity of that name.</summary>
    public SceneRendererTestsBuilder WithComponent<T>(string name, T component)
    {
        Entity entity = FindNamed(name);
        _game.World.Add(entity, component);
        return this;
    }

    /// <summary>Adds a chunk entity drawing the batch, as a scatter or a brush would.</summary>
    public SceneRendererTestsBuilder WithBatch(InstanceBatch batch)
    {
        _game.World.Create(new InstancedMesh(batch));
        return this;
    }

    /// <summary>Moves the scene's entity of that name, as a system would between frames.</summary>
    /// <summary>Sets how many world units the scene's camera shows from bottom to top, as a zoom would.</summary>
    public SceneRendererTestsBuilder WithViewHeight(float height)
    {
        Entity entity = FindNamed("Camera");
        ref Camera camera = ref _game.World.Get<Camera>(entity);
        camera.OrthographicHeight = height;
        return this;
    }

    public SceneRendererTestsBuilder WithPosition(string name, Vector3 position)
    {
        Entity entity = FindNamed(name);
        ref Transform transform = ref _game.World.Get<Transform>(entity);
        transform.Position = position;
        return this;
    }

    /// <summary>
    /// Poses the scene's entity of that name in every frame from now on, as the animation module would: its model's joints, in
    /// order, changed in the palette when they differ from the frame before's, in the box <see cref="WithSkinBounds"/> gave, if any.
    /// </summary>
    public SceneRendererTestsBuilder WithPose(string name, params PosedJoint[] joints)
    {
        _poses[name] = joints;
        return this;
    }

    /// <summary>Poses the entity with its model's first joint still and its second moved by <paramref name="offset"/>.</summary>
    public SceneRendererTestsBuilder WithSecondJointAt(string name, Vector3 offset)
    {
        PosedJoint moved = PosedJoint.Moved(offset);
        return WithPose(name, PosedJoint.Still, moved);
    }

    /// <summary>Weighs the posed entity's morphs, in its model's order, in every frame from now on, as the animation module would.</summary>
    public SceneRendererTestsBuilder WithMorphs(string name, params float[] weights)
    {
        _morphs[name] = weights;
        return this;
    }

    /// <summary>Gives the posed entity's skin the box it stays in, in its own space, as the animation module measures it.</summary>
    public SceneRendererTestsBuilder WithSkinBounds(string name, Bounds bounds)
    {
        _skinBounds[name] = bounds;
        return this;
    }

    /// <summary>Stops posing the entity, so it draws in its bind pose, as one the animation module did not gather.</summary>
    public SceneRendererTestsBuilder WithoutPose(string name)
    {
        _poses.Remove(name);
        return this;
    }

    /// <summary>Without a call, the ambient light is full, so meshes show their plain base color.</summary>
    public SceneRendererTestsBuilder WithLight(Vector3 sunDirection, float ambient)
    {
        _sunDirection = sunDirection;
        _ambient = ambient;
        return this;
    }

    /// <summary>Changes the mood the renderer and baker get; the sun, ambient light and fog come from their own calls.</summary>
    public SceneRendererTestsBuilder WithMood(Func<LightingMood, LightingMood> change)
    {
        _mood = change(_mood);
        return this;
    }

    /// <summary>Without a height falloff, the fog is even everywhere.</summary>
    public SceneRendererTestsBuilder WithFog(float density, Vector3 color, float height = 0, float heightFalloff = 0)
    {
        _fogDensity = density;
        _fogColor = color;
        _fogHeight = height;
        _fogHeightFalloff = heightFalloff;
        return this;
    }

    /// <summary>Adds a source of meshes to the game's, as a module would.</summary>
    public SceneRendererTestsBuilder WithMeshSource(IMeshSource source)
    {
        MeshSources meshes = _game.Services.GetService<MeshSources>()!;
        meshes.Add(source);
        return this;
    }

    /// <summary>Sets up the renderer itself, such as its feature switches, before it draws.</summary>
    public SceneRendererTestsBuilder WithRenderer(Action<SceneRenderer> configure)
    {
        _configure = configure;
        return this;
    }

    /// <summary>Skips the test where the device has no ray queries.</summary>
    public SceneRendererTestsBuilder WithRayQueries()
    {
        _needsRayQueries = true;
        return this;
    }

    /// <summary>Gives the device DLSS with Ray Reconstruction, stood in for by <see cref="StandInUpscaler"/>s.</summary>
    public SceneRendererTestsBuilder WithRayReconstruction()
    {
        _rayReconstruction = true;
        return this;
    }

    /// <summary>Creates the device without ray queries, as on a GPU that has none.</summary>
    public SceneRendererTestsBuilder WithoutRayQueries()
    {
        _features = GraphicsFeatures.None;
        return this;
    }

    public SceneRendererTestsBuilder WithTargetSize(int size)
    {
        _targetSize = size;
        return this;
    }

    /// <summary>Renders the world into a new 4x4 target (or the size given) and reads it back as Rgba8 pixels, top row first.</summary>
    public uint[] Render()
    {
        IGraphicsDevice device = BuildDevice();
        SceneRenderer renderer = BuildRenderer(device);
        renderer.Mood = BuildMood();
        _configure?.Invoke(renderer);

        TextureDescription colorDescription = new(_targetSize, _targetSize, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        using ITexture color = device.CreateTexture(colorDescription);
        int pitch = PixelFormat.Rgba8UNorm.GetCopyRowPitch(_targetSize);
        BufferDescription readbackDescription = new(pitch * _targetSize, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using IBuffer readback = device.CreateBuffer(readbackDescription);
        _commands ??= device.CreateCommandList();
        ICommandList commands = _commands;
        PoseSkins();

        commands.Begin();
        renderer.Render(commands, _game.World, color);
        commands.Barrier(color, ResourceState.CopySource);
        commands.CopyTextureToBuffer(color, readback, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        uint[] pixels = new uint[_targetSize * _targetSize];
        byte[] row = new byte[_targetSize * 4];
        for (int y = 0; y < _targetSize; y++)
        {
            readback.Read(row, (long)y * pitch);
            Span<uint> destination = pixels.AsSpan(y * _targetSize, _targetSize);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(destination);
        }

        return pixels;
    }

    /// <summary>Renders the world that many frames in a row, as a window would, and gives the last one's pixels.</summary>
    public uint[] RenderFrames(int count)
    {
        uint[] pixels = Render();
        for (int frame = 1; frame < count; frame++)
        {
            pixels = Render();
        }

        return pixels;
    }

    /// <summary>Renders the world and reads back one of the G-buffer's targets of four bytes a texel, each texel's bytes as a little-endian number, top row first.</summary>
    public uint[] RenderTexels(Func<GBuffer, ITexture> target)
    {
        byte[] bytes = RenderGBuffer(target);
        return MemoryMarshal.Cast<byte, uint>(bytes).ToArray();
    }

    /// <summary>Renders the world and reads back one of the G-buffer's targets of half floats, every channel of every texel in order, top row first.</summary>
    public float[] RenderHalfs(Func<GBuffer, ITexture> target)
    {
        byte[] bytes = RenderGBuffer(target);
        ReadOnlySpan<Half> halfs = MemoryMarshal.Cast<byte, Half>(bytes);
        float[] values = new float[halfs.Length];
        for (int index = 0; index < values.Length; index++)
        {
            values[index] = (float)halfs[index];
        }

        return values;
    }

    /// <summary>Renders the world and reads back one of the G-buffer's targets of two half floats a texel, top row first.</summary>
    public Vector2[] RenderHalfPairs(Func<GBuffer, ITexture> target)
    {
        float[] halfs = RenderHalfs(target);
        Vector2[] pairs = new Vector2[halfs.Length / 2];
        for (int index = 0; index < pairs.Length; index++)
        {
            pairs[index] = new Vector2(halfs[index * 2], halfs[(index * 2) + 1]);
        }

        return pairs;
    }

    /// <summary>
    /// Renders the world with a pass at the end of the pipeline tracing the rays against the acceleration structure the frame data
    /// names: what each hit first, or all misses when the frame traced no rays (<see cref="TracedRays"/>).
    /// </summary>
    public RayHit[] TraceRays(params (Vector3 Origin, Vector3 Direction)[] rays)
    {
        IGraphicsDevice device = BuildDevice();
        SceneRenderer renderer = BuildRenderer(device);
        using RayTracePass pass = new(device, rays);
        renderer.Pipeline.Add(pass);
        try
        {
            Render();
        }
        finally
        {
            renderer.Pipeline.Remove(pass);
        }

        TracedRays = pass.TracedRays;
        return pass.ReadHits();
    }

    /// <summary>Whether the frame <see cref="TraceRays"/> rendered last traced rays.</summary>
    public bool TracedRays { get; private set; }

    /// <summary>Unfolds a normal the geometry pass folded onto an octahedron.</summary>
    public static Vector3 DecodeNormal(Vector2 folded)
    {
        Vector3 normal = new(folded.X, folded.Y, 1 - MathF.Abs(folded.X) - MathF.Abs(folded.Y));
        float fold = Math.Clamp(-normal.Z, 0, 1);
        normal.X += normal.X >= 0 ? -fold : fold;
        normal.Y += normal.Y >= 0 ? -fold : fold;
        return Vector3.Normalize(normal);
    }

    /// <summary>Creates a baker on the test device, reading the same content folder, lit like the renderer.</summary>
    public IrradianceBaker BuildBaker()
    {
        IGraphicsDevice device = BuildDevice();
        IrradianceBaker baker = new(device, new ContentManager(_contentFolder));
        baker.Renderer.Mood = BuildMood();
        return baker;
    }

    public World World => _game.World;

    /// <summary>What the last <see cref="Render"/> drew and culled.</summary>
    public RenderStatistics Statistics => _renderer!.Statistics;

    public RenderProfile Profile => _renderer!.Profile;

    /// <summary>Whether the device under test writes timestamps, so frames are timed on the GPU too.</summary>
    public bool HasTimestamps => _device!.Features.HasFlag(GraphicsFeatures.Timestamps);

    /// <summary>A pixel as Rgba8UNorm bytes read back little-endian.</summary>
    /// <summary>The next mip level of RGBA8 texels: each texel the average of the two by two below it.</summary>
    private static uint[] HalveLevel(uint[] texels, int width, int height)
    {
        int halfWidth = Math.Max(width / 2, 1);
        int halfHeight = Math.Max(height / 2, 1);
        uint[] half = new uint[halfWidth * halfHeight];
        for (int y = 0; y < halfHeight; y++)
        {
            for (int x = 0; x < halfWidth; x++)
            {
                uint packed = 0;
                for (int channel = 0; channel < 4; channel++)
                {
                    int sum = 0;
                    int count = 0;
                    for (int dy = 0; dy < 2 && y * 2 + dy < height; dy++)
                    {
                        for (int dx = 0; dx < 2 && x * 2 + dx < width; dx++)
                        {
                            uint texel = texels[(y * 2 + dy) * width + x * 2 + dx];
                            sum += (int)((texel >> (channel * 8)) & 0xFF);
                            count++;
                        }
                    }

                    uint average = (uint)(sum / count);
                    packed |= average << (channel * 8);
                }

                half[y * halfWidth + x] = packed;
            }
        }

        return half;
    }

    public static uint Rgba(byte r, byte g, byte b, byte a) => (uint)(r | g << 8 | b << 16 | a << 24);

    public static (byte Red, byte Green, byte Blue) Channels(uint pixel) => ((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16));

    public void Dispose()
    {
        _renderer?.Dispose();
        _commands?.Dispose();
        _device?.Dispose();
        _game.Dispose();
        _loggerFactory.Dispose();
        Directory.Delete(_contentFolder, recursive: true);
        _logs.Errors.Should().BeEmpty("the device logged no errors");
    }

    // Screen-space shadows and post effects stay off unless a test asks for them, so pixels show the plain lighting.
    private LightingMood BuildMood()
    {
        LightingMood mood = _mood with
        {
            SunDirection = _sunDirection,
            Ambient = _ambient,
            FogDensity = _fogDensity,
            FogColor = _fogColor,
            FogHeight = _fogHeight,
            FogHeightFalloff = _fogHeightFalloff,
        };
        return mood;
    }

    private SceneRenderer BuildRenderer(IGraphicsDevice device)
    {
        if (_renderer is null)
        {
            _renderer = new SceneRenderer(device, _content, PixelFormat.Rgba8UNorm);
            SceneRendererSetup setup = _game.Services.GetService<SceneRendererSetup>()!;
            setup.Apply(_renderer);
            _renderer.Skins = _skins;
        }

        return _renderer;
    }

    /// <summary>Renders the world with a pass at the end of the pipeline copying the target out, and reads its texels back tightly packed, top row first.</summary>
    private byte[] RenderGBuffer(Func<GBuffer, ITexture> target)
    {
        IGraphicsDevice device = BuildDevice();
        SceneRenderer renderer = BuildRenderer(device);
        int widestPitch = PixelFormat.Rgba16Float.GetCopyRowPitch(_targetSize);
        BufferDescription readbackDescription = new(widestPitch * _targetSize, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using IBuffer readback = device.CreateBuffer(readbackDescription);
        GBufferReadbackPass pass = new(target, readback);
        renderer.Pipeline.Add(pass);
        try
        {
            Render();
        }
        finally
        {
            renderer.Pipeline.Remove(pass);
        }

        int rowSize = pass.Format.GetRowSize(_targetSize);
        int pitch = pass.Format.GetCopyRowPitch(_targetSize);
        byte[] bytes = new byte[rowSize * _targetSize];
        for (int y = 0; y < _targetSize; y++)
        {
            Span<byte> row = bytes.AsSpan(y * rowSize, rowSize);
            readback.Read(row, (long)y * pitch);
        }

        return bytes;
    }

    // Reserves every posed entity's room in the palette, then fills each joint as a dual quaternion beside its scale.
    private void PoseSkins()
    {
        _skins.Begin();
        List<(PosedJoint[] Joints, float[] Morphs, SkinPose Pose)> rooms = [];
        foreach ((string name, PosedJoint[] joints) in _poses)
        {
            Entity entity = FindNamed(name);
            float[] morphs = _morphs.GetValueOrDefault(name, []);
            bool moved = !_posed.TryGetValue(name, out PosedJoint[]? before) || !before.SequenceEqual(joints);
            bool morphed = !_morphed.TryGetValue(name, out float[]? weighed) || !weighed.SequenceEqual(morphs);
            bool scaled = joints.Any(static joint => joint.Scale != Vector3.One);
            SkinPose pose = _skins.Reserve(entity.Id, joints.Length, scaled, moved || morphed, morphs.Length);
            if (_skinBounds.TryGetValue(name, out Bounds bounds))
            {
                _skins.SetBounds(pose, bounds);
            }

            rooms.Add((joints, morphs, pose));
            _posed[name] = joints;
            _morphed[name] = morphs;
        }

        foreach ((PosedJoint[] joints, float[] morphs, SkinPose pose) in rooms)
        {
            Span<float> weights = _skins.GetMorphs(pose);
            morphs.CopyTo(weights);
            Span<Vector4> room = _skins.GetJoints(pose);
            Span<Vector4> scales = _skins.GetScales(pose);
            for (int joint = 0; joint < joints.Length; joint++)
            {
                PosedJoint posed = joints[joint];
                Quaternion moved = new(posed.Translation, 0);
                Quaternion dual = moved * posed.Rotation * 0.5f;
                room[joint * 2] = new Vector4(posed.Rotation.X, posed.Rotation.Y, posed.Rotation.Z, posed.Rotation.W);
                room[(joint * 2) + 1] = new Vector4(dual.X, dual.Y, dual.Z, dual.W);
                if (!scales.IsEmpty)
                {
                    scales[joint] = new Vector4(posed.Scale, 0);
                }
            }
        }
    }

    private Entity FindNamed(string name)
    {
        Entity? found = null;
        QueryDescription named = new QueryDescription().WithAll<EntityName>();
        _game.World.Query(in named, (Entity entity, ref EntityName entityName) =>
        {
            if (entityName.Value == name)
            {
                found = entity;
            }
        });
        return found!.Value;
    }

    private IGraphicsDevice BuildDevice()
    {
        if (_device is not null)
        {
            return _device;
        }

        GraphicsDeviceOptions options = new() { Validation = true, Features = _features };
        try
        {
            _device = new VulkanGraphicsDevice(options, _loggerFactory);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_needsRayQueries && !_device.Features.HasFlag(GraphicsFeatures.RayQueries))
        {
            Assert.Skip($"{_device.AdapterName} has no ray queries.");
        }

        if (_rayReconstruction)
        {
            _device = new UpscalingDevice(_device, GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction);
        }

        return _device;
    }
}

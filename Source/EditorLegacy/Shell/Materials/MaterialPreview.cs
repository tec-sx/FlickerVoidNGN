using System.Numerics;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EditorLegacy.Assets.Materials;
using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EditorLegacy.Materials;

/// <summary>
/// Renders materials on a grey sphere, cube or plane in a day, night or indoor mood, each reflecting a world of its own, with the game's own renderer, on a device of its own, and reads the image
/// back, so the material editor can show it without sharing textures with Avalonia. It reads the editor's content, so the
/// material's textures are found, and writes the preview meshes and the material being shown into a hidden folder there.
/// </summary>
public sealed class MaterialPreview : IMaterialPreview, IDisposable
{
    private const string FolderName = ".material-preview";
    private const string MaterialPath = FolderName + "/Preview.fvmat";
    private const string SpherePath = FolderName + "/Sphere.glb";
    private const string CubePath = FolderName + "/Cube.glb";
    private const string PlanePath = FolderName + "/Plane.glb";
    private const PixelFormat Format = PixelFormat.Rgba8UNormSrgb;
    private const float CameraHeight = 1.2f;
    private const float CameraDistance = 3.2f;

    // The engine's reflections (public domain panoramas from Poly Haven, CC0), one a mood.
    private const string DayReflection = "Engine/Rendering/Reflections/Quarry.jpg";
    private const string NightReflection = "Engine/Rendering/Reflections/Moonless Golf.jpg";
    private const string IndoorsReflection = "Engine/Rendering/Reflections/Venice Sunset.jpg";

    private readonly string _folder;
    private readonly ContentManager _content;
    private readonly Game _game;
    private readonly Entity _mesh;
    private readonly Entity _lamp;
    private readonly VulkanGraphicsDevice _device;
    private readonly SceneRenderer _renderer;
    private readonly ICommandList _commands;
    private ITexture? _target;
    private IBuffer? _readback;

    /// <summary>Throws <see cref="GraphicsUnavailableException"/> without a Vulkan GPU.</summary>
    public MaterialPreview(ILoggerFactory loggerFactory, string contentRoot)
    {
        _content = new ContentManager(contentRoot);
        _folder = _content.GetFullPath(FolderName);
        Directory.CreateDirectory(_folder);
        ModelData sphere = PreviewMeshes.CreateSphere(radius: 0.75f, rings: 32, segments: 48);
        WriteModel(Path.ChangeExtension(SpherePath, ".fvmodel"), sphere);
        ModelData cube = PreviewMeshes.CreateCube(size: 0.95f);
        WriteModel(Path.ChangeExtension(CubePath, ".fvmodel"), cube);
        ModelData plane = PreviewMeshes.CreatePlane(size: 1.3f);
        WriteModel(Path.ChangeExtension(PlanePath, ".fvmodel"), plane);
        _game = new Game(loggerFactory);
        _game.AddRendering();
        CreateCamera(_game.World);
        _mesh = _game.World.Create(new Transform(), new MeshRenderer { Mesh = SpherePath });
        _lamp = _game.World.Create(new Transform(), new PointLight { Intensity = 0 });
        try
        {
            _device = new VulkanGraphicsDevice(new GraphicsDeviceOptions(), loggerFactory);
        }
        catch
        {
            _game.Dispose();
            Directory.Delete(_folder, recursive: true);
            throw;
        }

        _renderer = new SceneRenderer(_device, _content, Format);
        _commands = _device.CreateCommandList();
    }

    public byte[] Render(MaterialFile material, PreviewView view, int size)
    {
        WriteMaterial(material);
        string mesh = view.Shape switch
        {
            PreviewShape.Cube => CubePath,
            PreviewShape.Plane => PlanePath,
            _ => SpherePath,
        };
        float yaw = view.Yaw;
        Light(view.Mood, view.LightYaw);
        World world = _game.World;
        Transform turned = new() { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) };
        MeshRenderer renderer = new() { Mesh = mesh, Materials = [MaterialPath] };
        world.Set(_mesh, turned);
        world.Set(_mesh, renderer);
        Resize(size);
        ITexture target = _target!;
        IBuffer readback = _readback!;
        _commands.Begin();
        _renderer.Render(_commands, world, target);
        _commands.Barrier(target, ResourceState.CopySource);
        _commands.CopyTextureToBuffer(target, readback, 0);
        _commands.End();
        _device.Submit(_commands);
        _device.WaitIdle();
        return ReadPixels(readback, size);
    }

    public void Dispose()
    {
        _device.WaitIdle();
        _commands.Dispose();
        _readback?.Dispose();
        _target?.Dispose();
        _renderer.Dispose();
        _device.Dispose();
        _game.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Looks down at the shape a little from in front, framing it with a margin.</summary>
    private static void CreateCamera(World world)
    {
        float pitch = -MathF.Atan2(CameraHeight, CameraDistance);
        Transform transform = new()
        {
            Position = new Vector3(0, CameraHeight, CameraDistance),
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch),
        };
        Camera camera = new() { Projection = CameraProjection.Perspective, FieldOfView = 32, NearPlane = 0.1f, FarPlane = 20 };
        world.Create(transform, camera);
    }

    /// <summary>
    /// Lights the shape in the mood, its sun or lamp turned about the shape by the yaw, with nothing screen-based to darken a
    /// lone shape. The sun lights by one less the ambient light, so a mood without it is all ambient light, kept faint.
    /// </summary>
    private void Light(PreviewMood mood, float lightYaw)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, lightYaw);
        Vector3 sun = Vector3.Normalize(new Vector3(0.6f, -0.5f, -0.7f));
        LightingMood lit = new() { SunDirection = Vector3.Transform(sun, turn), Ambient = 0.3f, AmbientOcclusion = 0, ContactShadowLength = 0, Reflection = DayReflection };
        PointLight lamp = new() { Intensity = 0 };
        Vector3 lampPosition = Vector3.Zero;
        switch (mood)
        {
            case PreviewMood.Night:
                lit.Ambient = 1;
                lit.Exposure = 0.12f;
                lit.Tint = new Vector3(0.6f, 0.75f, 1.2f);
                lit.Reflection = NightReflection;
                lamp = new PointLight { Color = new Vector3(1, 0.62f, 0.3f), Intensity = 40, Range = 6 };
                lampPosition = new Vector3(-1.2f, 0.6f, 1.1f);
                break;
            case PreviewMood.Indoors:
                lit.Ambient = 1;
                lit.Exposure = 0.2f;
                lit.Reflection = IndoorsReflection;
                lamp = new PointLight { Color = new Vector3(1, 0.85f, 0.65f), Intensity = 20, Range = 6 };
                lampPosition = new Vector3(0.4f, 1.6f, 0.8f);
                break;
        }

        // The preview's content may lack the engine's reflections (the editor's tests draw from content of their own).
        string builtReflection = Path.ChangeExtension(lit.Reflection!, ".dds");
        if (!File.Exists(_content.GetFullPath(builtReflection)))
        {
            lit.Reflection = null;
        }

        _renderer.Mood = lit;
        Transform placed = new() { Position = Vector3.Transform(lampPosition, turn) };
        _game.World.Set(_lamp, placed);
        _game.World.Set(_lamp, lamp);
    }

    private static byte[] ReadPixels(IBuffer readback, int size)
    {
        int pitch = Format.GetCopyRowPitch(size);
        int rowBytes = size * 4;
        byte[] pixels = new byte[rowBytes * size];
        for (int y = 0; y < size; y++)
        {
            Span<byte> row = pixels.AsSpan(y * rowBytes, rowBytes);
            readback.Read(row, (long)y * pitch);
        }

        return pixels;
    }

    private void WriteModel(string path, ModelData model)
    {
        string fullPath = _content.GetFullPath(path);
        using FileStream stream = File.Create(fullPath);
        ModelFile.Write(model, stream);
    }

    private void WriteMaterial(MaterialFile material)
    {
        string fullPath = _content.GetFullPath(MaterialPath);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(material, RenderingJsonContext.Default.MaterialFile);
        File.WriteAllBytes(fullPath, json);
        _content.NotifyChanged(MaterialPath);
    }

    private void Resize(int size)
    {
        if (_target is not null && _target.Description.Width == size)
        {
            return;
        }

        _readback?.Dispose();
        _target?.Dispose();
        TextureDescription target = new(size, size, Format, TextureUsage.RenderTarget | TextureUsage.CopySource) { Name = "Material preview" };
        _target = _device.CreateTexture(target);
        int pitch = Format.GetCopyRowPitch(size);
        BufferDescription readback = new(pitch * size, BufferUsage.CopyDestination, MemoryLocation.Readback);
        _readback = _device.CreateBuffer(readback);
    }
}

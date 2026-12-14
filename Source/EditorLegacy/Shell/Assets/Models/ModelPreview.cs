using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EngineLegacy.Animation;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// Draws the import popup's preview with the game's renderer, on a device of its own, and reads the image back: the model as
/// the content build made it, posed by its take, its skeleton's bones drawn over it, framed from the popup's turn and lit from
/// over the viewer's shoulder, on an empty background. It reads the editor's content, so the model is made again as the build
/// remakes it.
/// </summary>
public sealed class ModelPreview : IModelPreview, IDisposable
{
    private const PixelFormat Format = PixelFormat.Rgba8UNormSrgb;
    private const float FieldOfView = 30;
    private const float BoneWidth = 1.5f;
    private const float JointRadius = 2.5f;

    /// <summary>The share of the preview's height or width the model takes at most, leaving a little room round it.</summary>
    private const float Fill = 0.9f;

    // The engine's day reflection (a public domain panorama from Poly Haven, CC0).
    private const string Reflection = "Engine/Rendering/Reflections/Quarry.jpg";

    private static readonly Vector4 BoneColor = new(0.9f, 0.85f, 0.75f, 0.85f);
    private static readonly Vector4 JointColor = EditorIcons.SelectedColor;

    // From over the viewer's left shoulder, turned with the view, so the side the viewer sees stays lit as the model turns.
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(0.6f, -0.5f, -0.7f));

    private readonly IContentManager _content;
    private readonly Game _game;
    private readonly AnimationSystem _animation;
    private readonly Entity _model;
    private readonly Entity _camera;
    private readonly EditorCamera _view = new() { FieldOfView = FieldOfView };
    private readonly LightingMood _mood = new() { Ambient = 0.3f, AmbientOcclusion = 0, ContactShadowLength = 0, Exposure = 2 };
    private readonly VulkanGraphicsDevice _device;
    private readonly SceneRenderer _renderer;
    private readonly OverlayPass _overlay;
    private readonly ICommandList _commands;
    private ITexture? _target;
    private IBuffer? _readback;
    private string? _shown;
    private string? _take;
    private string? _builtPath;
    private bool _stale = true;
    private Vector3 _centre;
    private float _halfHeight = 1;
    private float _reach = 1;

    /// <summary>Throws <see cref="GraphicsUnavailableException"/> without a Vulkan GPU.</summary>
    public ModelPreview(ILoggerFactory loggerFactory, IContentManager content)
    {
        _content = content;
        _game = new Game(loggerFactory);
        _game.AddRendering();
        _game.Services.AddService(content);
        _animation = _game.AddAnimation();
        _model = _game.World.Create(new Transform(), new MeshAnimator());
        _camera = _game.World.Create(new Transform(), new Camera());
        try
        {
            GraphicsDeviceOptions options = new();
            _device = new VulkanGraphicsDevice(options, loggerFactory);
        }
        catch
        {
            _game.Dispose();
            throw;
        }

        _renderer = new SceneRenderer(_device, content, Format) { Skins = _animation.Palette, Mood = _mood };
        ShaderLibrary shaders = ShaderLibrary.ForEngine("Editor");
        string icons = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "EditorIcons");
        _overlay = new OverlayPass(_device, shaders, Format, icons);
        _renderer.Pipeline.Add(_overlay);
        _commands = _device.CreateCommandList();
        string reflection = Path.ChangeExtension(Reflection, ".dds");
        string builtReflection = content.GetFullPath(reflection);
        if (File.Exists(builtReflection))
        {
            _mood.Reflection = Reflection;
        }

        _content.Changed += HandleChanged;
    }

    public byte[] Render(ModelPreviewView view, float seconds, int width, int height)
    {
        World world = _game.World;
        Show(view.Model, view.Take);
        if (world.Has<Hidden>(_model))
        {
            world.Remove<Hidden>(_model);
        }

        // Posed while drawn, then hidden from the draw alone, so its bones still show without it.
        _animation.Play(seconds);
        if (!view.ShowsMesh)
        {
            world.Add(_model, new Hidden());
        }

        Aim(view, (float)width / height);
        DrawBones(view.ShowsSkeleton, height);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, view.Yaw);
        _mood.SunDirection = Vector3.Transform(Sun, turn);
        Resize(width, height);
        ITexture target = _target!;
        IBuffer readback = _readback!;
        _commands.Begin();
        _renderer.Render(_commands, world, target);
        _commands.Barrier(target, ResourceState.CopySource);
        _commands.CopyTextureToBuffer(target, readback, 0);
        _commands.End();
        _device.Submit(_commands);
        _device.WaitIdle();
        return ReadPixels(readback, width, height);
    }

    public void Dispose()
    {
        _content.Changed -= HandleChanged;
        _device.WaitIdle();
        _commands.Dispose();
        _readback?.Dispose();
        _target?.Dispose();
        _renderer.Dispose();
        _device.Dispose();
        _game.Dispose();
    }

    /// <summary>
    /// Draws the model from its take's start once it is another model or take, and only once the content build has made it, its
    /// rest framed again each time the build makes it anew.
    /// </summary>
    private void Show(string model, string? take)
    {
        World world = _game.World;
        if (!ContentManager.PathComparer.Equals(_shown, model))
        {
            _shown = model;
            string built = Path.ChangeExtension(model, ".fvmodel");
            _builtPath = _content.GetFullPath(built);
            _stale = true;
            _take = null;
        }

        if (take != _take || _stale)
        {
            _take = take;
            MeshAnimator animator = new() { Animation = take };
            world.Set(_model, animator);
        }

        if (!_stale)
        {
            return;
        }

        _stale = false;
        bool drawn = world.Has<MeshRenderer>(_model);
        if (!TryReadBounds())
        {
            if (drawn)
            {
                world.Remove<MeshRenderer>(_model);
            }

            return;
        }

        MeshRenderer renderer = new() { Mesh = model };
        if (drawn)
        {
            world.Set(_model, renderer);
            return;
        }

        world.Add(_model, renderer);
    }

    /// <summary>
    /// The middle of the model's rest as the build made it, its half height and its reach from the upright through its middle,
    /// which it turns about; false while there is no model to read.
    /// </summary>
    private bool TryReadBounds()
    {
        if (_builtPath is null || !File.Exists(_builtPath))
        {
            return false;
        }

        ModelData model;
        try
        {
            using FileStream stream = File.OpenRead(_builtPath);
            model = ModelFile.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return false;
        }

        Vector3 min = new(float.MaxValue);
        Vector3 max = new(float.MinValue);
        foreach (MeshPart part in model.Parts)
        {
            foreach (MeshVertex vertex in part.Vertices)
            {
                min = Vector3.Min(min, vertex.Position);
                max = Vector3.Max(max, vertex.Position);
            }
        }

        if (min.X > max.X)
        {
            _centre = Vector3.Zero;
            _halfHeight = 1;
            _reach = 1;
            return true;
        }

        _centre = (min + max) / 2;
        _halfHeight = Math.Max((max.Y - min.Y) / 2, 1e-4f);
        _reach = 1e-4f;
        foreach (MeshPart part in model.Parts)
        {
            foreach (MeshVertex vertex in part.Vertices)
            {
                Vector2 across = new(vertex.Position.X - _centre.X, vertex.Position.Z - _centre.Z);
                float length = across.Length();
                _reach = Math.Max(_reach, length);
            }
        }

        return true;
    }

    /// <summary>
    /// Looks at the model's middle from the view's turn, as near as lets it fill the preview's height or width at any turn about
    /// its upright, so it keeps its size as it turns; its near side looks bigger, so the view backs off by half its reach.
    /// </summary>
    private void Aim(ModelPreviewView view, float aspect)
    {
        float sine = MathF.Sin(view.Pitch);
        float tall = (_halfHeight * MathF.Cos(view.Pitch)) + (_reach * MathF.Abs(sine));
        float halfAngle = float.DegreesToRadians(FieldOfView) / 2;
        float slope = MathF.Tan(halfAngle);
        float byHeight = tall / slope;
        float byWidth = _reach / (slope * aspect);
        float distance = (Math.Max(byHeight, byWidth) / Fill) + (_reach / 2);
        _view.LookAt(_centre, view.Yaw, view.Pitch, distance);
        float radius = new Vector2(_halfHeight, _reach).Length();
        Camera camera = new()
        {
            Projection = CameraProjection.Perspective,
            FieldOfView = FieldOfView,
            NearPlane = distance / 100,
            FarPlane = (distance + radius) * 4,
        };
        Transform transform = _view.ToTransform();
        _game.World.Set(_camera, transform, camera);
    }

    /// <summary>A line from each joint to its parent and a dot at each joint, in front of the model, as the take poses them.</summary>
    private void DrawBones(bool shows, int height)
    {
        OverlayBuilder overlay = _overlay.Overlay;
        overlay.Begin(_view, height);
        if (!shows || !_animation.TryGetPose(_model, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose))
        {
            return;
        }

        ReadOnlySpan<int> parents = skeleton.Parents;
        for (int joint = 0; joint < pose.Length; joint++)
        {
            Vector3 at = pose[joint].Translation;
            int parent = parents[joint];
            if (parent >= 0)
            {
                overlay.AddLine(pose[parent].Translation, at, BoneColor, BoneWidth);
            }

            overlay.AddDot(at, JointRadius, JointColor);
        }
    }

    private void HandleChanged(string fullPath)
    {
        if (_builtPath is not null && ContentManager.PathComparer.Equals(fullPath, _builtPath))
        {
            _stale = true;
        }
    }

    private static byte[] ReadPixels(IBuffer readback, int width, int height)
    {
        int pitch = Format.GetCopyRowPitch(width);
        int rowBytes = width * 4;
        byte[] pixels = new byte[rowBytes * height];
        for (int y = 0; y < height; y++)
        {
            Span<byte> row = pixels.AsSpan(y * rowBytes, rowBytes);
            readback.Read(row, (long)y * pitch);
        }

        return pixels;
    }

    private void Resize(int width, int height)
    {
        if (_target is not null && _target.Description.Width == width && _target.Description.Height == height)
        {
            return;
        }

        _device.WaitIdle();
        _readback?.Dispose();
        _target?.Dispose();
        TextureDescription target = new(width, height, Format, TextureUsage.RenderTarget | TextureUsage.CopySource) { Name = "Model preview" };
        _target = _device.CreateTexture(target);
        int pitch = Format.GetCopyRowPitch(width);
        BufferDescription readback = new(pitch * height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        _readback = _device.CreateBuffer(readback);
    }
}

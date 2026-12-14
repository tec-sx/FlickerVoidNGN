using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EditorLegacy.Core.Viewports;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Upscaling;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Textures;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EditorLegacy.Viewports;

/// <summary>
/// Renders the edited world and the grid on the engine's Vulkan device into a shared texture the size of the viewport. The scene is
/// drawn into an sRGB texture and its bytes copied into the shared one, which Avalonia imports as plain UNorm and shows as it is.
/// A selected camera's view is drawn by a second renderer without the editor passes and copied into the bottom right corner, framed.
/// </summary>
internal sealed class ViewportRenderer : IDisposable
{
    /// <summary>Avalonia creates its side of the shared image with all four uses, so ours must match for the memory to be compatible.</summary>
    private const TextureUsage SharedUsage = TextureUsage.RenderTarget | TextureUsage.CopySource | TextureUsage.CopyDestination | TextureUsage.ShaderRead;
    private const PixelFormat SharedFormat = PixelFormat.Rgba8UNorm;
    private const PixelFormat ViewFormat = PixelFormat.Rgba8UNormSrgb;

    /// <summary>The preview's width as a share of the viewport's, and its distance from the corner in pixels.</summary>
    private const int PreviewShare = 4;
    private const int PreviewMargin = 12;
    private const int PreviewMinimumWidth = 64;
    private const int FrameWidth = 1;

    /// <summary>The editor's accent colour as sRGB bytes; the frame texture is UNorm, so its bytes land in the view as they are.</summary>
    private static readonly Vector4 FrameColor = new(0.847f, 0.584f, 0.353f, 1);

    private readonly VulkanGraphicsDevice _device;
    private readonly SceneRenderer _scene;
    private readonly GridPass _grid;
    private readonly OverlayPass _overlay;
    private readonly CommandListRing _commandLists;
    private readonly IContentManager _content;
    private ITexture? _view;
    private SceneRenderer? _previewScene;
    private ITexture? _preview;
    private ITexture? _frame;

    /// <summary>Creates the device with what the settings need as the editor starts: ray queries, and DLSS when the viewport upscales.</summary>
    public ViewportRenderer(ILoggerFactory loggerFactory, IContentManager content, bool validation, RenderingSettings settings)
    {
        GraphicsFeatures features = GraphicsFeatures.RayQueries;
        if (settings.ViewportUpscaling.Value != UpscaleMode.Off)
        {
            features |= GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction;
        }

        GraphicsDeviceOptions options = new() { Validation = validation, Features = features };
        _device = new VulkanGraphicsDevice(options, loggerFactory);
        _scene = new SceneRenderer(_device, content, ViewFormat) { Sky = true };
        settings.ApplyToViewport(_scene);
        ShaderLibrary shaders = ShaderLibrary.ForEngine("Editor");
        _grid = new GridPass(_device, shaders, ViewFormat);
        _scene.Pipeline.Add(_grid);
        string icons = Path.Combine(AppContext.BaseDirectory, "Content", "Engine", "EditorIcons");
        _overlay = new OverlayPass(_device, shaders, ViewFormat, icons);
        _scene.Pipeline.Add(_overlay);
        _commandLists = new CommandListRing(_device, SceneRenderer.MaxFramesInFlight);
        _content = content;
    }

    public string AdapterName => _device.AdapterName;

    public VulkanSharedTexture? Target { get; private set; }

    /// <summary>What the overlay pass draws over the scene each frame.</summary>
    public OverlayBuilder Overlay => _overlay.Overlay;

    /// <summary>The light and grade the scene is drawn with.</summary>
    public LightingMood Mood
    {
        get => _scene.Mood;
        set => _scene.Mood = value;
    }

    /// <summary>Turns the world's mesh names into models; give it the edited game's, so the meshes its modules make are drawn.</summary>
    public MeshSources Meshes
    {
        get => _scene.Meshes;
        set => _scene.Meshes = value;
    }

    /// <summary>The posed skins of the world's characters; give it the edited game's, so they are drawn as they move.</summary>
    public SkinPalette? Skins
    {
        get => _scene.Skins;
        set => _scene.Skins = value;
    }

    public bool ShowGrid
    {
        get => _grid.Visible;
        set => _grid.Visible = value;
    }

    /// <summary>The grid's cell in metres; every tenth line is drawn stronger.</summary>
    public float GridSize
    {
        get => _grid.CellSize;
        set
        {
            _grid.CellSize = value;
            _grid.MajorCellSize = value * 10;
        }
    }

    /// <summary>Whether the scene is drawn flat, each face in one tone with a thin line round it, as a plan is.</summary>
    public bool FlatLook
    {
        get => _scene.FlatLook;
        set => _scene.FlatLook = value;
    }

    /// <summary>Recreates the textures at the new size; returns false when they already have that size.</summary>
    public bool Resize(int width, int height)
    {
        if (Target is not null && Target.Texture.Description.Width == width && Target.Texture.Description.Height == height)
        {
            return false;
        }

        _device.WaitIdle();
        Target?.Dispose();
        _view?.Dispose();
        TextureDescription shared = new(width, height, SharedFormat, SharedUsage) { Name = "Viewport" };
        Target = _device.CreateSharedTexture(shared);
        TextureDescription view = new(width, height, ViewFormat, TextureUsage.RenderTarget | TextureUsage.CopySource | TextureUsage.CopyDestination) { Name = "Viewport view" };
        _view = _device.CreateTexture(view);
        _preview?.Dispose();
        _preview = null;
        _frame?.Dispose();
        _frame = null;
        return true;
    }

    /// <summary>
    /// Renders a frame into the shared texture and hands it over in the CopySource state, with the preview camera's view in a corner
    /// when there is one; call <see cref="Resize"/> first.
    /// </summary>
    /// <summary>Draws a frame with the renderer set as the edited game's settings say now (the project settings window and the settings file change them).</summary>
    public void Render(World world, RenderingSettings settings, in Camera camera, in Transform cameraTransform, RenderCamera? preview, in ViewportDepthFade depthFade)
    {
        settings.ApplyToViewport(_scene);
        _scene.DepthFade = depthFade.View;
        _scene.Focus = depthFade.Focus;
        VulkanSharedTexture target = Target!;
        ITexture view = _view!;
        // A list per frame in flight: beginning one waits for the frame that used it three frames ago, not the one just sent.
        ICommandList commands = _commandLists.Next();
        target.BeginFrame();
        commands.Begin();
        _scene.Render(commands, world, view, camera, cameraTransform);
        if (preview is { } previewCamera)
        {
            RenderPreview(commands, world, view, previewCamera, depthFade);
        }

        commands.Barrier(view, ResourceState.CopySource);
        commands.Barrier(target.Texture, ResourceState.CopyDestination);
        commands.CopyTexture(view, target.Texture);
        commands.Barrier(target.Texture, ResourceState.CopySource);
        commands.End();
        _device.Submit(commands);
        target.EndFrame();
    }

    /// <summary>Draws the preview camera's view the viewport's shape, a quarter of its width, and copies it framed into the bottom right.</summary>
    private void RenderPreview(ICommandList commands, World world, ITexture view, in RenderCamera preview, in ViewportDepthFade depthFade)
    {
        int viewWidth = view.Description.Width;
        int viewHeight = view.Description.Height;
        int width = viewWidth / PreviewShare;
        int height = width * viewHeight / viewWidth;
        if (width < PreviewMinimumWidth)
        {
            return;
        }

        if (_preview is null || _frame is null)
        {
            TextureDescription previewDescription = new(width, height, ViewFormat, TextureUsage.RenderTarget | TextureUsage.CopySource) { Name = "Camera preview" };
            _preview = _device.CreateTexture(previewDescription);
            int framed = FrameWidth * 2;
            TextureDescription frameDescription = new(width + framed, height + framed, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource) { Name = "Camera preview frame" };
            _frame = _device.CreateTexture(frameDescription);
        }

        _previewScene ??= new SceneRenderer(_device, _content, ViewFormat) { Sky = true };
        _previewScene.Mood = _scene.Mood;
        _previewScene.Meshes = _scene.Meshes;
        _previewScene.Skins = _scene.Skins;
        _previewScene.MaxSkinWeights = _scene.MaxSkinWeights;
        _previewScene.DepthFade = depthFade.Preview;
        _previewScene.Focus = depthFade.Focus;
        _previewScene.Render(commands, world, _preview, preview.Camera, preview.Transform);
        commands.Barrier(_frame, ResourceState.RenderTarget);
        ColorTarget frameClear = new(_frame, LoadAction.Clear, FrameColor);
        commands.BeginRendering([frameClear]);
        commands.EndRendering();

        int x = viewWidth - width - PreviewMargin;
        int y = viewHeight - height - PreviewMargin;
        commands.Barrier(_frame, ResourceState.CopySource);
        commands.Barrier(_preview, ResourceState.CopySource);
        commands.Barrier(view, ResourceState.CopyDestination);
        commands.CopyTexture(_frame, view, x - FrameWidth, y - FrameWidth);
        commands.CopyTexture(_preview, view, x, y);
    }

    public void Dispose()
    {
        _device.WaitIdle();
        _commandLists.Dispose();
        _preview?.Dispose();
        _frame?.Dispose();
        _previewScene?.Dispose();
        Target?.Dispose();
        _view?.Dispose();
        _scene.Dispose();
        _device.Dispose();
    }
}

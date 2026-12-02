using System.Drawing;

using Arch.Core;

using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Rendering;
using FlickerVoid.Engine.Rendering.Lighting;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Moods;
using FlickerVoid.Engine.Rendering.Serialization;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Jobs;
using FlickerVoid.Engine.Runtime.Scenes;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.Engine.Ui.Stages;

/// <summary>
/// A small scene shown in the interface, such as the protagonist in the hub or an item being inspected: its scene file (models, lights,
/// a camera, a mood) loaded into a world of its own, spun by its turntables and animated, and while a <see cref="StageView"/> shows it,
/// rendered with the game's renderer into <see cref="Texture"/> as part of the frame, which the game's interface draws over its controls
/// at <see cref="Area"/>. The image never leaves the GPU, so a turning stage neither stalls the frame nor changes the interface's drawing.
/// </summary>
public sealed class Stage : IDisposable
{
    /// <summary>The format of <see cref="Texture"/>: sRGB, alpha premultiplied, transparent where no paint lies.</summary>
    public const PixelFormat Format = PixelFormat.Rgba8UNormSrgb;

    private readonly IGraphicsDevice _device;
    private readonly SceneLoader _loader;
    private readonly SceneRenderer _renderer;
    private readonly AnimationSystem _animation;

    public Stage(IGraphicsDevice device, IContentManager content, ISceneSpawner spawner, string scene, ILoggerFactory loggerFactory)
    {
        _device = device;
        ILogger<SceneLoader> logger = loggerFactory.CreateLogger<SceneLoader>();
        _loader = new SceneLoader(spawner, content, World, logger);
        _loader.Load(scene);
        _renderer = new SceneRenderer(device, content, Format);
        string? mood = SceneMood.Find(World);
        if (mood is not null)
        {
            MoodOverride file = content.Load(mood, RenderingJsonContext.Default.MoodOverride);
            _renderer.Mood = file.ToMood();
        }

        SkinPalette skins = new();
        _renderer.Skins = skins;
        _animation = new AnimationSystem(World, skins, () => content, () => Jobs.Inline);
    }

    public World World { get; } = World.Create();

    /// <summary>Where the view showing the stage sits, in the interface's pixels; the stage renders at its size.</summary>
    public Rectangle Area { get; set; }

    /// <summary>Set while a view shows the stage; a hidden stage only spins.</summary>
    public bool IsShown { get; set; }

    /// <summary>The last image drawn, left readable by shaders; null until the stage is first drawn.</summary>
    public ITexture? Texture { get; private set; }

    public void Drag(float pixels) => TurntableSystem.Drag(World, pixels);

    /// <summary>Spins the turntables and plays the animations.</summary>
    public void Update(float seconds)
    {
        TurntableSystem.Spin(World, seconds);
        _animation.Play(seconds);
    }

    /// <summary>Renders the stage into <see cref="Texture"/> with the frame's commands while it is shown; false when hidden or empty.</summary>
    public bool Draw(ICommandList commands)
    {
        if (!IsShown || Area.Width <= 0 || Area.Height <= 0)
        {
            return false;
        }

        ITexture target = Resize();
        _renderer.Render(commands, World, target);
        commands.Barrier(target, ResourceState.ShaderRead);
        return true;
    }

    public void Dispose()
    {
        _device.WaitIdle();
        Texture?.Dispose();
        _renderer.Dispose();
        _animation.Dispose();
        _loader.Dispose();
        World.Destroy(World);
    }

    private ITexture Resize()
    {
        if (Texture is { } texture && texture.Description.Width == Area.Width && texture.Description.Height == Area.Height)
        {
            return texture;
        }

        // The texture may still be read by a frame in flight.
        _device.WaitIdle();
        Texture?.Dispose();
        TextureDescription description = new(Area.Width, Area.Height, Format, TextureUsage.RenderTarget | TextureUsage.ShaderRead) { Name = "Stage" };
        Texture = _device.CreateTexture(description);
        return Texture;
    }
}

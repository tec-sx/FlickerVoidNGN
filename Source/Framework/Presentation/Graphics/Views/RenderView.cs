using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Framework.Presentation.Graphics.Views;

/// <summary>
/// One picture of the world: the game's, a stage in a menu, an editor's viewport. It draws one layer's scene through its camera with
/// its own renderer, into the window or into a texture of its own. Choosing what it shows is Direction's, or whoever made it.
/// </summary>
public sealed class RenderView : IDisposable
{
    /// <summary>Where it looks from and through which lens; set by whoever directs the view.</summary>
    public CameraSetup Camera;

    public bool Enabled = true;

    /// <summary>Set when the shot changed: the frame history (temporal effects, the upscaler's) starts afresh at the next draw.</summary>
    public bool Cut;

    /// <summary>The layer whose scene it draws.</summary>
    public int Layer;

    /// <summary>The Engine's renderer drawing it, with its settings (rays, upscaling, depth fades) and its passes.</summary>
    public readonly Renderer Renderer;

    private GpuTexture? _target;

    internal uint Cuts;

    internal RenderView(Renderer renderer, GpuTexture? target, int layer)
    {
        Renderer = renderer;
        _target = target;
        Layer = layer;
        CameraProjection lens = CameraProjection.Perspective(60, 0.1f, 1000);
        Camera = CameraSetup.FromPose(in lens, Vector3.Zero, Quaternion.Identity);
    }

    /// <summary>The texture it draws into; null for the main view drawing into the window.</summary>
    public GpuTexture? Target
    {
        get
        {
            return _target;
        }
    }

    /// <summary>Takes a new texture to draw into, the old one disposed; the GPU must be done with the old one.</summary>
    internal void Retarget(GpuTexture target)
    {
        if (_target is not null)
        {
            _target.Dispose();
        }

        _target = target;
        Cut = true;
    }

    /// <summary>The light and the look it draws with: sun, sky, ambient, fog, grade; the renderer's own.</summary>
    public LightingMood Mood
    {
        get
        {
            return Renderer.Mood;
        }

        set
        {
            Renderer.Mood = value;
        }
    }

    public void Dispose()
    {
        Renderer.Dispose();
        if (_target is not null)
        {
            _target.Dispose();
        }
    }
}

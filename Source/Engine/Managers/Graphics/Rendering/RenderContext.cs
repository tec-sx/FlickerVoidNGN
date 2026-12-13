using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Samplers;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>What the passes of one frame share: the scene, the view, the targets and what earlier passes worked out. Everyone reads it; only the renderer and its passes set it.</summary>
public sealed class RenderContext
{
    private int[] _visibleMeshes = new int[256];
    private GpuLight[] _lights = new GpuLight[64];
    private BoundingSphere[] _lightSpheres = new BoundingSphere[64];
    private Matrix4x4[] _previousWorlds = new Matrix4x4[256];

    internal RenderContext(MeshTable meshes, MaterialTable materials, TextureTable textures, ScreenTargets targets)
    {
        Meshes = meshes;
        Materials = materials;
        Textures = textures;
        Targets = targets;
    }

    public RenderScene Scene { get; internal set; } = null!;

    public MeshTable Meshes { get; }

    public MaterialTable Materials { get; }

    public TextureTable Textures { get; }

    /// <summary>The scene's textures at the render size and the bloom at the output's.</summary>
    public ScreenTargets Targets { get; }

    public CommandList Commands { get; internal set; } = null!;

    public GpuTexture ColorTarget { get; internal set; } = null!;

    /// <summary>The output's width: the color target's.</summary>
    public int Width { get; internal set; }

    /// <summary>The output's height: the color target's.</summary>
    public int Height { get; internal set; }

    /// <summary>The width the scene is drawn at before post-processing: the output's, or an upscaler's smaller one.</summary>
    public int RenderWidth { get; internal set; }

    /// <summary>The height the scene is drawn at before post-processing: the output's, or an upscaler's smaller one.</summary>
    public int RenderHeight { get; internal set; }

    /// <summary>
    /// How far the frame's view is moved for an upscaler, in render pixels right and down, from -0.5 to 0.5; zero without one. The
    /// frame data's view carries it, while <see cref="View"/> stays without it for passes drawing at the output's size.
    /// </summary>
    public Vector2 Jitter { get; internal set; }

    /// <summary>
    /// Whether what passes keep from frame to frame starts afresh this frame, as the view jumped or the targets were made anew:
    /// the first frame, a camera cut, and a change of size.
    /// </summary>
    public bool ResetsHistory { get; internal set; }

    public CameraSetup Camera { get; internal set; }

    public CameraView View { get; internal set; }

    public LightingMood Mood { get; internal set; } = new LightingMood();

    /// <summary>Which of the frames in flight this is; per-frame buffers indexed by it are safe to overwrite.</summary>
    public int FrameSlot { get; internal set; }

    /// <summary>The bindless index of this frame's data buffer, set between Prepare and Execute.</summary>
    public uint FrameBuffer { get; internal set; }

    /// <summary>Rows of the scene's meshes that passed culling, found once and read by every pass.</summary>
    public ReadOnlySpan<int> VisibleMeshes
    {
        get { return new ReadOnlySpan<int>(_visibleMeshes, 0, VisibleCount); }
    }

    internal int VisibleCount;

    /// <summary>The draws of the visible meshes' parts, in the order of the frame buffer's draw records.</summary>
    public DrawList Draws { get; } = new DrawList();

    /// <summary>Whether point and spot lights light the scene.</summary>
    public bool LocalLights { get; internal set; } = true;

    /// <summary>Whether the sky fills what the scene leaves empty.</summary>
    public bool Sky { get; internal set; }

    /// <summary>Whether opaque surfaces are drawn flat instead of lit.</summary>
    public bool FlatLook { get; internal set; }

    public DepthFade DepthFade { get; internal set; }

    /// <summary>Whether the depth fade is measured from <see cref="Focus"/>, else from the camera.</summary>
    public bool HasFocus { get; internal set; }

    public Vector3 Focus { get; internal set; }

    /// <summary>The renderer's time in seconds, which rain ripples and other moving looks follow.</summary>
    public float Time { get; internal set; }

    public GBuffer GBuffer
    {
        get { return Targets.GBuffer; }
    }

    public GpuTexture Depth
    {
        get { return Targets.Depth; }
    }

    /// <summary>A white pixel, drawn where a part has no painting.</summary>
    public GpuTexture White { get; internal set; } = null!;

    /// <summary>Wraps; materials and canvases sample with it.</summary>
    public GpuSampler Sampler { get; internal set; } = null!;

    /// <summary>Clamps; screen textures sample with it.</summary>
    public GpuSampler ClampSampler { get; internal set; } = null!;

    /// <summary>The frame's lights as the shaders read them, in the order of the frame buffer's lights.</summary>
    public ReadOnlySpan<GpuLight> Lights
    {
        get { return new ReadOnlySpan<GpuLight>(_lights, 0, LightCount); }
    }

    /// <summary>The ball each light reaches, by the same number.</summary>
    public ReadOnlySpan<BoundingSphere> LightSpheres
    {
        get { return new ReadOnlySpan<BoundingSphere>(_lightSpheres, 0, LightCount); }
    }

    public int LightCount { get; private set; }

    internal void AddLight(in GpuLight light, in BoundingSphere sphere)
    {
        if (LightCount == _lights.Length)
        {
            Array.Resize(ref _lights, _lights.Length * 2);
            Array.Resize(ref _lightSpheres, _lightSpheres.Length * 2);
        }

        _lights[LightCount] = light;
        _lightSpheres[LightCount] = sphere;
        LightCount++;
    }

    /// <summary>Where each visible mesh stood the frame before, by its row; its own place for one that was not drawn then.</summary>
    internal Matrix4x4[] PreviousWorlds
    {
        get { return _previousWorlds; }
    }

    /// <summary>Room for the visible rows, and the rows' worlds before, of a scene with this many meshes.</summary>
    internal Span<int> GetVisibleRoom(int meshes)
    {
        if (_visibleMeshes.Length < meshes)
        {
            int size = (int)BitOperations.RoundUpToPowerOf2((uint)meshes);
            _visibleMeshes = new int[size];
            _previousWorlds = new Matrix4x4[size];
        }

        return new Span<int>(_visibleMeshes, 0, meshes);
    }

    /// <summary>Forgets what the last frame's passes worked out.</summary>
    internal void Reset()
    {
        LightCount = 0;
        VisibleCount = 0;
        Draws.Clear();
        FrameBuffer = 0;
    }
}

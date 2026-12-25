using System;
using System.Numerics;
using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Coats;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Upscaling;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering;

/// <summary>What the passes of one frame share: the scene, the view, the targets and what earlier passes worked out. Everyone reads it; only the renderer and its passes set it.</summary>
public sealed class RenderContext
{
    /// <summary>What a row is drawn for: the view, a shadow, or rays that may meet it.</summary>
    internal const byte InView = 1;
    internal const byte InShadow = 2;
    internal const byte InRays = 4;

    private int[] _visibleMeshes = Array.Empty<int>();
    private GpuLight[] _lights = new GpuLight[64];
    private BoundingSphere[] _lightSpheres = new BoundingSphere[64];
    private Matrix4x4[] _previousWorlds = Array.Empty<Matrix4x4>();
    private byte[] _rowUse = Array.Empty<byte>();
    private int[] _rowFirstDraw = Array.Empty<int>();
    private int[] _rowDrawCount = Array.Empty<int>();
    private sbyte[] _rowLevel = Array.Empty<sbyte>();
    private ShadowView[] _shadowViews = new ShadowView[16];
    private GpuShadow[] _shadows = new GpuShadow[16];
    private BatchDraw[] _batches = new BatchDraw[16];
    private int _batchCount;
    private SkinnedCopyDraw[] _skinnedCopies = new SkinnedCopyDraw[16];
    private int _skinnedCopyCount;
    private readonly uint[] _rayShadowLamps = new uint[ShadowRayPass.LampSlots];
    private int[] _casterRows = new int[256];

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

    /// <summary>The mood's wind where the scene's time stands, from when the frame's data is written.</summary>
    public Wind Wind { get; internal set; }

    /// <summary>The picture of how far the plants near the view are pushed aside, none while all stand, and where it lies: its least x and z and 1 over its size.</summary>
    public uint TouchMap { get; internal set; }
    public Vector4 TouchRect { get; internal set; }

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

    // Whether a mesh row's ball holds a number that is not finite this frame, so the rows are checked one by one.
    internal bool OddBalls;

    /// <summary>The draws of the visible meshes' parts, in the order of the frame buffer's draw records.</summary>
    public DrawList Draws { get; } = new DrawList();

    /// <summary>Where a pass gathers its draws of single meshes and sends them together.</summary>
    internal DrawRuns Runs = null!;

    /// <summary>Whether point and spot lights light the scene.</summary>
    public bool LocalLights { get; internal set; } = true;

    /// <summary>Whether the GPU sorts the lights into the light clusters, else the CPU.</summary>
    public bool GpuLightClusters { get; internal set; } = true;

    /// <summary>This frame's buffer of light clusters sorted on the GPU, or null when the CPU sorts them into the frame buffer.</summary>
    public GpuBuffer? LightClusterBuffer { get; internal set; }

    /// <summary>Whether decals are drawn; the frame's by their places in the frame buffer, the one on top first, and the buffer that lists them by light cluster, null while none lies on anything in view.</summary>
    public bool DrawsDecals { get; internal set; }
    internal GpuDecal[] Decals = Array.Empty<GpuDecal>();
    internal int DecalCount;
    internal GpuBuffer? DecalClusterBuffer;

    /// <summary>Whether coats are drawn; those with paint on something in view, by their places in the frame buffer.</summary>
    public bool DrawsCoats { get; internal set; }
    internal GpuCoat[] Coats = Array.Empty<GpuCoat>();
    internal int CoatCount;

    /// <summary>Whether the frame traces rays: the renderer asks for it and the device has ray queries.</summary>
    public bool RayTracing { get; internal set; }

    /// <summary>
    /// While the frame traces rays, where the sun's shadow reaches, as a view and projection: the rows within it are traced though
    /// neither the camera nor a shadow map sees them.
    /// </summary>
    public Matrix4x4 SunReach { get; internal set; }
    public bool HasSunReach { get; internal set; }

    /// <summary>Whether irradiance probes may light the frame, and whether they may be traced live while it traces rays.</summary>
    public bool LightsByProbes { get; internal set; }
    public bool LiveProbes { get; internal set; }

    /// <summary>Whether probes light the frame (<see cref="Probes"/>), whether the frame traces them, and whether it bakes them.</summary>
    public bool HasProbes { get; internal set; }
    public bool TracesProbes { get; internal set; }
    public bool BakesProbes { get; internal set; }

    internal ProbeGrid Probes { get; set; }

    /// <summary>The scene as rays see it while the frame traces rays, else null.</summary>
    public GpuAccelerationStructure? AccelerationStructure { get; internal set; }

    /// <summary>The traced shadows of the sun and the lamps given a channel, and the traced occlusion, while the frame traces rays; else null.</summary>
    public GpuTexture? RayShadows { get; internal set; }
    public GpuTexture? RayOcclusion { get; internal set; }

    /// <summary>The frame's joints, which skinning reads, and those of the frame before; null when nothing is posed.</summary>
    public GpuBuffer? Joints { get; internal set; }
    public GpuBuffer? PreviousJoints { get; internal set; }

    /// <summary>The most joints that move a skinned vertex, 1 to 8; a skin made with more uses its strongest.</summary>
    public int MaxSkinWeights { get; internal set; } = SkinningPass.MostWeights;

    /// <summary>The lit fog integrated front to back, while the mood or a fog volume has fog, which the lighting pass reads; else null.</summary>
    public GpuBuffer? FogVolume { get; internal set; }

    /// <summary>Whether the sky fills what the scene leaves empty.</summary>
    public bool Sky { get; internal set; }

    /// <summary>The canvas the picture is laid on: the mood's, or none where the renderer leaves it out.</summary>
    public TextureHandle Canvas { get; internal set; }

    /// <summary>Whether opaque surfaces are drawn flat instead of lit.</summary>
    public bool FlatLook { get; internal set; }

    /// <summary>Whether the view goes down into the reliefs of materials that have depth.</summary>
    public bool Parallax { get; internal set; } = true;

    /// <summary>Whether the scene's water is drawn, and the bindless index of what its shaders read this frame, or none without water in view.</summary>
    public bool DrawsWater { get; internal set; }
    public uint Water { get; internal set; } = GpuLight.None;

    /// <summary>Whether the lens may reach into the scene's water.</summary>
    public bool EyeInWater { get; internal set; }

    public DepthFade DepthFade { get; internal set; }

    /// <summary>Whether the depth fade is measured from <see cref="Focus"/>, else from the camera.</summary>
    public bool HasFocus { get; internal set; }

    public Vector3 Focus { get; internal set; }

    public float FocusReach { get; internal set; }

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

    /// <summary>Wraps; canvases and reflections sample with it.</summary>
    public GpuSampler Sampler { get; internal set; } = null!;

    /// <summary>What materials sample their textures with: <see cref="Sampler"/>, or while upscaling one sharpened by the upscaler's mip bias.</summary>
    public GpuSampler MaterialSampler { get; internal set; } = null!;

    /// <summary>The upscaler that fills the output's size from the frame drawn at the render size, or null while the frame is drawn at the output's.</summary>
    public Upscaler? Upscaler { get; internal set; }

    /// <summary>Whether the upscaler also denoises the frame's traced rays, which are then read unfiltered.</summary>
    public bool Denoises { get; internal set; }

    /// <summary>Clamps; screen textures sample with it.</summary>
    public GpuSampler ClampSampler { get; internal set; } = null!;

    /// <summary>The box round every mesh of the scene but those drawn only as outlines, the space shadows can fall in.</summary>
    public Bounds World { get; internal set; }

    /// <summary>The views the shadow pass draws, the sun's first when it casts one.</summary>
    public ReadOnlySpan<ShadowView> ShadowViews
    {
        get { return new ReadOnlySpan<ShadowView>(_shadowViews, 0, ShadowViewCount); }
    }

    public int ShadowViewCount { get; private set; }

    /// <summary>The shadows as the lighting shaders read them, by number: the sun's, then each lamp's tiles.</summary>
    public ReadOnlySpan<GpuShadow> Shadows
    {
        get { return new ReadOnlySpan<GpuShadow>(_shadows, 0, ShadowCount); }
    }

    public int ShadowCount { get; private set; }

    /// <summary>The sun's shadow's number among <see cref="Shadows"/>, or <see cref="GpuLight.None"/>.</summary>
    public uint SunShadow { get; internal set; } = GpuLight.None;

    /// <summary>The bindless index of the shadow atlas, or <see cref="GpuLight.None"/> without shadows.</summary>
    public uint ShadowAtlas { get; internal set; } = GpuLight.None;

    /// <summary>The rows of the scene's meshes in each shadow view that draws any, one run a view.</summary>
    internal ReadOnlySpan<int> CasterRows
    {
        get { return new ReadOnlySpan<int>(_casterRows, 0, CasterRowCount); }
    }

    internal int CasterRowCount;

    /// <summary>What the last frame drew and culled.</summary>
    public RenderStatistics Statistics { get; } = new RenderStatistics();

    /// <summary>What the last frame was given that the picture cannot take, counted where each is read.</summary>
    public OddNumbers Odd { get; } = new OddNumbers();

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

    /// <summary>Adds a view for the shadow pass and its shadow for the shaders, and returns the shadow's number.</summary>
    internal uint AddShadow(in ShadowView view, in GpuShadow shadow)
    {
        if (ShadowViewCount == _shadowViews.Length)
        {
            Array.Resize(ref _shadowViews, _shadowViews.Length * 2);
            Array.Resize(ref _shadows, _shadows.Length * 2);
        }

        _shadowViews[ShadowViewCount] = view;
        _shadows[ShadowCount] = shadow;
        ShadowViewCount++;
        ShadowCount++;
        return (uint)(ShadowCount - 1);
    }

    /// <summary>Room for this many more caster rows after those found so far.</summary>
    internal Span<int> GetCasterRoom(int rows)
    {
        int wanted = CasterRowCount + rows;
        if (_casterRows.Length < wanted)
        {
            int size = (int)BitOperations.RoundUpToPowerOf2((uint)wanted);
            Array.Resize(ref _casterRows, size);
        }

        return new Span<int>(_casterRows, CasterRowCount, rows);
    }

    /// <summary>What each row is drawn for this frame, any of <see cref="InView"/>, <see cref="InShadow"/> and <see cref="InRays"/> together, or 0.</summary>
    internal byte[] RowUse
    {
        get { return _rowUse; }
    }

    /// <summary>The level of detail each row draws at this frame, and until it is picked the frame before's; -1 for a mesh with nothing to draw.</summary>
    internal sbyte[] RowLevel
    {
        get { return _rowLevel; }
    }

    /// <summary>The first of each drawn row's draws and how many it has, by row.</summary>
    internal int[] RowFirstDraw
    {
        get { return _rowFirstDraw; }
    }

    internal int[] RowDrawCount
    {
        get { return _rowDrawCount; }
    }

    /// <summary>Where each drawn mesh stood the frame before, by its row; its own place for one that was not drawn then.</summary>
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
            _rowUse = new byte[size];
            _rowFirstDraw = new int[size];
            _rowDrawCount = new int[size];
            _rowLevel = new sbyte[size];
            Array.Fill(_rowLevel, (sbyte)-1);
        }

        return new Span<int>(_visibleMeshes, 0, meshes);
    }

    /// <summary>The instance batches drawn this frame, which batch draws name by their place here.</summary>
    internal ReadOnlySpan<BatchDraw> Batches
    {
        get { return new ReadOnlySpan<BatchDraw>(_batches, 0, _batchCount); }
    }

    /// <summary>The draws of instanced skins this frame, the draws from <see cref="SkinDrawStart"/> on in order.</summary>
    internal ReadOnlySpan<SkinnedCopyDraw> SkinnedCopies
    {
        get { return new ReadOnlySpan<SkinnedCopyDraw>(_skinnedCopies, 0, _skinnedCopyCount); }
    }

    /// <summary>
    /// How many of the draws are the mesh rows'; the instanced skins' follow them, then from <see cref="BatchDrawStart"/> the
    /// instance batches'.
    /// </summary>
    public int SkinDrawStart { get; internal set; }

    public int BatchDrawStart { get; internal set; }

    /// <summary>The instanced skins the draw draws; false for a draw of anything else.</summary>
    internal bool TryGetSkinnedCopies(int draw, out SkinnedCopyDraw copies)
    {
        int index = draw - SkinDrawStart;
        if (draw < SkinDrawStart || draw >= BatchDrawStart)
        {
            copies = new SkinnedCopyDraw();
            return false;
        }

        copies = _skinnedCopies[index];
        return true;
    }

    /// <summary>The place among the frame's lights of the lamp traced in the slot, or <see cref="GpuLight.None"/>, also in a slot before a taken one: a lamp keeps its slot.</summary>
    internal uint GetRayShadowLamp(int slot)
    {
        return _rayShadowLamps[slot];
    }

    /// <summary>The light at that place among the frame's lights, to give it the shadow it was handed after it was added.</summary>
    internal ref GpuLight GetLight(int index)
    {
        return ref _lights[index];
    }

    /// <summary>Gives the light at that place among the frame's lights the lamp channel of that number, from 1.</summary>
    internal void SetRayShadowLamp(int channel, uint light)
    {
        _rayShadowLamps[channel - 1] = light;
    }

    internal void AddSkinnedCopies(in SkinnedCopyDraw copies)
    {
        if (_skinnedCopyCount == _skinnedCopies.Length)
        {
            Array.Resize(ref _skinnedCopies, _skinnedCopyCount * 2);
        }

        _skinnedCopies[_skinnedCopyCount] = copies;
        _skinnedCopyCount++;
    }

    internal void AddBatch(in BatchDraw batch)
    {
        if (_batchCount == _batches.Length)
        {
            Array.Resize(ref _batches, _batchCount * 2);
        }

        _batches[_batchCount] = batch;
        _batchCount++;
    }

    /// <summary>Forgets what the last frame's passes worked out.</summary>
    internal void Reset()
    {
        _batchCount = 0;
        _skinnedCopyCount = 0;
        Array.Fill(_rayShadowLamps, GpuLight.None);
        HasSunReach = false;
        HasProbes = false;
        TracesProbes = false;
        BakesProbes = false;
        Probes = new ProbeGrid();
        AccelerationStructure = null;
        RayShadows = null;
        RayOcclusion = null;
        SkinDrawStart = 0;
        BatchDrawStart = 0;
        Water = GpuLight.None;
        LightCount = 0;
        VisibleCount = 0;
        ShadowViewCount = 0;
        ShadowCount = 0;
        CasterRowCount = 0;
        SunShadow = GpuLight.None;
        ShadowAtlas = GpuLight.None;
        World = Bounds.Empty;
        Statistics.Reset();
        Draws.Clear();
        FrameBuffer = 0;
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Samplers;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Upscaling;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// Draws one view of a <see cref="RenderScene"/>: culls its meshes, picks each one's level of detail and lists the parts to draw,
/// gathers its lights, writes the frame's data, then records its passes in a fixed order, each a field of its own: the depth and
/// G-buffer, the screen shadows, the lighting into HDR and the post-processing into the output, graded as the <see cref="Mood"/>
/// says; passes added from above the Engine follow them.
/// </summary>
public sealed class Renderer : IDisposable
{
    private const double MaxTimeStep = 0.1;

    private static readonly Vector4 Background = new Vector4(0, 0, 0, 1);

    // What a row is drawn for this frame, in RenderContext.RowUse.
    private const byte InView = 1;
    private const byte InShadow = 2;
    private const byte InRays = 4;

    public readonly GraphicsDevice Device;

    /// <summary>The format of the color targets it draws into.</summary>
    public readonly PixelFormat ColorFormat;

    private readonly MeshTable _meshes;
    private readonly MaterialTable _materials;
    private readonly ScreenTargets _targets;
    private readonly GpuTexture _white;
    private readonly GpuSampler _sampler;
    private readonly GpuSampler _clampSampler;
    private readonly FrameDataWriter _frameData;
    private readonly MeshHistory _history = new MeshHistory();
    private readonly RenderContext _context;
    private readonly LightGatherPass _lightGather = new LightGatherPass();
    private readonly ShadowPass _shadows;
    private readonly GeometryPass _geometry;
    private readonly ScreenShadowPass _screenShadows;
    private readonly LightingPass _lighting;
    private readonly SkyPass _sky;
    private readonly FogVolumePass _fog;
    private readonly LightBeamPass _beams;
    private readonly WeatherPass _weather;
    private readonly OutlinePass _outlines;
    private readonly DebugViewPass _debugView;
    private readonly SkinningPass _skinning;
    private readonly RayTracingPass _rayTracing;
    private readonly ShadowRayPass _shadowRays;
    private readonly ProbePass _probes;
    private readonly InstancingPass _instancing;
    private readonly LightCullPass _lightCull;
    private readonly TransparentPass _transparent;
    private readonly DepthFadePass _depthFade;
    private readonly UpscalePass _upscale;
    private readonly PostProcessPass _post;
    private readonly JitterSequence _jitter = new JitterSequence();
    private Upscaler? _upscaler;
    private GpuSampler? _sharpSampler;
    private readonly List<IRenderPass> _added = new List<IRenderPass>();
    private readonly ColorTarget[] _clear = new ColorTarget[1];
    private uint _cuts;
    private bool _drawn;
    private long _lastTimestamp;
    private double _time;

    internal Renderer(GraphicsDevice device, ResourceManager resources, ShaderLibrary shaders, MeshTable meshes, MaterialTable materials, TextureTable textures, PixelFormat colorFormat, int framesInFlight)
    {
        Device = device;
        ColorFormat = colorFormat;
        _meshes = meshes;
        _materials = materials;
        _targets = new ScreenTargets(device);
        TextureDescription whiteDescription = new TextureDescription(1, 1, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        whiteDescription.Name = "White";
        byte[] whitePixel = new byte[] { 255, 255, 255, 255 };
        _white = device.CreateTexture(whiteDescription, whitePixel);
        SamplerDescription wrap = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        _sampler = device.CreateSampler(wrap);
        SamplerDescription clamp = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp);
        _clampSampler = device.CreateSampler(clamp);
        _frameData = new FrameDataWriter(device, framesInFlight);
        _context = new RenderContext(meshes, materials, textures, _targets);
        _context.White = _white;
        _context.Sampler = _sampler;
        _context.ClampSampler = _clampSampler;
        _context.MaterialSampler = _sampler;
        _shadows = new ShadowPass(device, shaders);
        _geometry = new GeometryPass(device, shaders, resources, materials);
        _screenShadows = new ScreenShadowPass(device, shaders);
        _lighting = new LightingPass(device, shaders);
        _sky = new SkyPass(device, shaders, framesInFlight);
        _fog = new FogVolumePass(device, shaders, framesInFlight);
        _beams = new LightBeamPass(device, shaders);
        _weather = new WeatherPass(device, shaders);
        _outlines = new OutlinePass(device, shaders, colorFormat);
        _debugView = new DebugViewPass(device, shaders, colorFormat);
        _skinning = new SkinningPass(device, shaders, meshes, _history, framesInFlight);
        _rayTracing = new RayTracingPass(device, meshes, _skinning, framesInFlight);
        _shadowRays = new ShadowRayPass(device, shaders);
        _probes = new ProbePass(device, shaders);
        _instancing = new InstancingPass(device, shaders, meshes, materials, framesInFlight);
        _lightCull = new LightCullPass(device, shaders, framesInFlight);
        _transparent = new TransparentPass(device, shaders, resources, materials);
        _depthFade = new DepthFadePass(device, shaders);
        _upscale = new UpscalePass(device, shaders);
        _post = new PostProcessPass(device, shaders, colorFormat, framesInFlight);
    }

    /// <summary>How the scene is lit and graded.</summary>
    public LightingMood Mood { get; set; } = new LightingMood();

    /// <summary>Whether point and spot lights light the scene; switch it off to judge the sun and ambient light alone.</summary>
    public bool LocalLights { get; set; } = true;

    /// <summary>What the frame shows: the lit scene, or one of the G-buffer's targets or the depth in its place.</summary>
    public DebugView DebugView { get; set; }

    /// <summary>How far the line drawn round an outlined mesh reaches from its silhouette, in output pixels.</summary>
    public int OutlineWidth { get; set; } = 2;

    /// <summary>The most joints that move a skinned vertex, 1 to 8; a skin made with more uses its strongest, and far levels half as many a level.</summary>
    public int MaxSkinWeights { get; set; } = SkinningPass.MostWeights;

    /// <summary>
    /// Whether frames trace rays where the device has ray queries: the shadows of the sun and of the first three shadow-casting lamps,
    /// and the ambient light's occlusion, in place of shadow maps and screen shadows; on by default.
    /// </summary>
    public bool RayTracing { get; set; } = true;

    /// <summary>
    /// How DLSS fills the output: off draws at the output's size, Quality draws at about two thirds of it and upscales, DLAA draws
    /// at its size and smooths; off where the device has no DLSS.
    /// </summary>
    public UpscaleMode Upscaling { get; set; }

    /// <summary>Whether DLSS Ray Reconstruction denoises the traced shadows and occlusion while it upscales a frame that traces rays, in place of the renderer's own filter; on by default, where the device has it.</summary>
    public bool RayReconstruction { get; set; } = true;

    /// <summary>The upscaler the last frame was drawn for, or null while frames are drawn at the output's size.</summary>
    internal Upscaler? ActiveUpscaler
    {
        get { return _upscaler; }
    }

    /// <summary>Whether the scene's irradiance probes light it; on by default.</summary>
    public bool Probes { get; set; } = true;

    /// <summary>Whether frames that trace rays trace the scene's first irradiance volume's probes live; on by default.</summary>
    public bool LiveProbes { get; set; } = true;

    /// <summary>
    /// Another renderer whose live probes this one lights with, such as the game view's for an editor's preview of the same scene;
    /// while that one traces none, this one lights with the baked probes. Null traces its own.
    /// </summary>
    public Renderer? ProbesFrom { get; set; }

    internal ProbePass ProbePass
    {
        get { return _probes; }
    }

    /// <summary>Whether the GPU sorts the lights into the light clusters each frame, else the CPU.</summary>
    public bool GpuLightClusters { get; set; } = true;

    /// <summary>
    /// Whether a sky gradient fills what the scene leaves empty; the game's window and the editor's views draw it, while stages,
    /// previews and probe bakes leave the background empty.
    /// </summary>
    public bool Sky { get; set; }

    /// <summary>
    /// Whether opaque surfaces are drawn flat instead of lit: each face one tone by the way it faces, with a thin line where faces and
    /// objects meet, as the editor's creators show what is being made.
    /// </summary>
    public bool FlatLook { get; set; }

    /// <summary>Whether the depth fade is drawn; on by default.</summary>
    public bool DepthFades { get; set; } = true;

    /// <summary>The depth fade drawn in place of the mood's, such as a camera preview's in an editor; null draws the mood's.</summary>
    public DepthFade? DepthFade { get; set; }

    /// <summary>The world point the depth fade is measured from in place of the scene's; null keeps the scene's.</summary>
    public Vector3? Focus { get; set; }

    /// <summary>What the last frame drew and culled.</summary>
    public RenderStatistics Statistics
    {
        get { return _context.Statistics; }
    }

    /// <summary>What the last frame's passes shared, for tests and tools that look into a frame.</summary>
    public RenderContext Context
    {
        get { return _context; }
    }

    /// <summary>A pass from above the Engine, drawn after the built-in ones, such as the editor's grid and overlay; the renderer disposes it.</summary>
    public void AddPass(IRenderPass pass)
    {
        _added.Add(pass);
    }

    /// <summary>Takes an added pass out, without disposing it; false when it was not added.</summary>
    public bool RemovePass(IRenderPass pass)
    {
        return _added.Remove(pass);
    }

    /// <summary>Draws the scene from its first camera into the color target, or clears it without one; leaves it in the RenderTarget state.</summary>
    public void Render(CommandList commands, RenderScene scene, GpuTexture colorTarget)
    {
        if (scene.CameraCount == 0)
        {
            commands.Barrier(colorTarget, ResourceState.RenderTarget);
            _clear[0] = new ColorTarget(colorTarget, LoadAction.Clear, Background);
            commands.BeginRendering(_clear);
            commands.EndRendering();
            return;
        }

        RenderView(commands, scene, colorTarget, scene.Cameras[0]);
    }

    /// <summary>Draws the scene through the given camera; leaves the target in the RenderTarget state.</summary>
    public void Render(CommandList commands, RenderScene scene, GpuTexture colorTarget, in CameraSetup camera)
    {
        RenderView(commands, scene, colorTarget, camera);
    }

    public void Dispose()
    {
        for (int index = 0; index < _added.Count; index++)
        {
            _added[index].Dispose();
        }

        _added.Clear();
        _post.Dispose();
        _upscale.Dispose();
        if (_upscaler != null)
        {
            _upscaler.Dispose();
        }

        if (_sharpSampler != null)
        {
            _sharpSampler.Dispose();
        }

        _depthFade.Dispose();
        _beams.Dispose();
        _weather.Dispose();
        _outlines.Dispose();
        _debugView.Dispose();
        _instancing.Dispose();
        _probes.Dispose();
        _shadowRays.Dispose();
        _rayTracing.Dispose();
        _skinning.Dispose();
        _fog.Dispose();
        _lightCull.Dispose();
        _transparent.Dispose();
        _sky.Dispose();
        _lighting.Dispose();
        _screenShadows.Dispose();
        _geometry.Dispose();
        _shadows.Dispose();
        _frameData.Dispose();
        _targets.Dispose();
        _clampSampler.Dispose();
        _sampler.Dispose();
        _white.Dispose();
    }

    private void RenderView(CommandList commands, RenderScene scene, GpuTexture colorTarget, in CameraSetup camera)
    {
        int width = colorTarget.Description.Width;
        int height = colorTarget.Description.Height;
        bool rayTracing = RayTracing && (Device.Features & GraphicsFeatures.RayQueries) != 0;
        bool newUpscaler = EnsureUpscaler(width, height, rayTracing);
        int renderWidth = width;
        int renderHeight = height;
        Vector2 jitter = Vector2.Zero;
        GpuSampler materialSampler = _sampler;
        bool denoises = false;
        Upscaler? upscaler = _upscaler;
        if (upscaler != null)
        {
            renderWidth = upscaler.RenderWidth;
            renderHeight = upscaler.RenderHeight;
            denoises = upscaler.Description.Denoises;
            int phases = JitterSequence.Phases(renderWidth, width, denoises);
            jitter = _jitter.Next(phases);
            materialSampler = _sharpSampler!;
        }

        bool upscaled = upscaler != null;
        bool newTargets = _targets.Ensure(renderWidth, renderHeight, width, height, upscaled);
        bool cut = scene.Cuts != _cuts;
        _cuts = scene.Cuts;

        RenderContext context = _context;
        context.Reset();
        context.Scene = scene;
        context.Commands = commands;
        context.ColorTarget = colorTarget;
        context.Width = width;
        context.Height = height;
        context.RenderWidth = renderWidth;
        context.RenderHeight = renderHeight;
        context.Jitter = jitter;
        context.Upscaler = upscaler;
        context.Denoises = denoises;
        context.MaterialSampler = materialSampler;
        context.ResetsHistory = !_drawn || newUpscaler || newTargets || cut;
        _drawn = true;
        RenderStatistics statistics = context.Statistics;
        statistics.RenderWidth = renderWidth;
        statistics.RenderHeight = renderHeight;
        statistics.OutputWidth = width;
        statistics.OutputHeight = height;
        statistics.Upscaled = upscaled;
        statistics.Denoised = denoises;
        context.Camera = camera;
        context.View = CameraView.Create(camera, width, height);
        context.Mood = Mood;
        context.LocalLights = LocalLights;
        context.GpuLightClusters = GpuLightClusters;
        context.RayTracing = rayTracing;
        context.LightsByProbes = Probes;
        context.LiveProbes = LiveProbes;
        context.MaxSkinWeights = Math.Clamp(MaxSkinWeights, 1, SkinningPass.MostWeights);
        context.FlatLook = FlatLook;
        context.Sky = Sky;
        context.DepthFade = new DepthFade();
        if (DepthFades)
        {
            DepthFade? own = DepthFade;
            if (own.HasValue)
            {
                context.DepthFade = own.Value;
            }
            else
            {
                context.DepthFade = Mood.ToDepthFade();
            }
        }

        Vector3? focus = Focus;
        context.HasFocus = scene.HasFocus;
        context.Focus = scene.Focus;
        if (focus.HasValue)
        {
            context.HasFocus = true;
            context.Focus = focus.Value;
        }

        context.Time = Advance();
        context.FrameSlot = _frameData.Advance();

        CullView(context);
        _instancing.Cull(context);
        _lightGather.Prepare(context);
        ProbePass? probesFrom = null;
        Renderer? owner = ProbesFrom;
        if (owner != null)
        {
            probesFrom = owner.ProbePass;
        }

        _probes.Prepare(context, probesFrom);
        if (context.ShadowViewCount > 0)
        {
            context.ShadowAtlas = _shadows.Atlas.BindlessIndex;
        }

        CullCasters(context);
        CullTraced(context);
        _skinning.Prepare(context);
        GatherDraws(context);
        _skinning.AddDraws(context);
        _instancing.AddDraws(context);
        _rayTracing.Prepare(context);
        _shadowRays.Prepare(context);
        _transparent.Prepare(context);
        _lightCull.Prepare(context);
        _fog.Prepare(context);
        _beams.Prepare(context);
        _weather.Prepare(context);
        _upscale.Prepare(context);
        for (int index = 0; index < _added.Count; index++)
        {
            _added[index].Prepare(context);
        }

        GpuBuffer frame = _frameData.Write(context);
        context.FrameBuffer = frame.BindlessIndex;

        _skinning.Execute(context);
        _rayTracing.Execute(context);
        _probes.Execute(context);
        _lightCull.Execute(context);
        _instancing.Execute(context);
        _shadows.Execute(context);
        _geometry.Execute(context);
        if (context.RayShadows == null)
        {
            _screenShadows.Execute(context);
        }

        _shadowRays.Execute(context);
        _fog.Execute(context);
        _lighting.Execute(context);
        _sky.Execute(context);
        _transparent.Execute(context);
        _weather.Execute(context);
        _beams.Execute(context);
        _depthFade.Execute(context);
        _upscale.Execute(context);
        _post.Execute(context);
        _debugView.Execute(context, DebugView);
        _outlines.Execute(context, OutlineWidth);
        for (int index = 0; index < _added.Count; index++)
        {
            _added[index].Execute(context);
        }
    }

    /// <summary>
    /// Makes an upscaler, with a sampler sharpening textures by its mip bias, when the mode, the output's size or whether it
    /// denoises the frame's traced rays changed, or drops them while upscaling is off or the device has no DLSS; says whether it
    /// made one.
    /// </summary>
    private bool EnsureUpscaler(int width, int height, bool rayTracing)
    {
        UpscaleMode mode = Upscaling;
        GraphicsFeatures features = Device.Features;
        if ((features & GraphicsFeatures.Dlss) == 0)
        {
            mode = UpscaleMode.Off;
        }

        bool denoises = mode != UpscaleMode.Off && rayTracing && RayReconstruction && (features & GraphicsFeatures.RayReconstruction) != 0;
        UpscalerDescription description = new UpscalerDescription(mode, width, height);
        description.Denoises = denoises;
        Upscaler? existing = _upscaler;
        if (existing != null && existing.Description.Equals(description))
        {
            return false;
        }

        if (existing == null && mode == UpscaleMode.Off)
        {
            return false;
        }

        if (existing != null)
        {
            existing.Dispose();
            _upscaler = null;
            _sharpSampler!.Dispose();
            _sharpSampler = null;
        }

        if (mode == UpscaleMode.Off)
        {
            return false;
        }

        Upscaler made = Device.CreateUpscaler(description)!;
        _upscaler = made;
        float renderShare = (float)made.RenderWidth / width;
        SamplerDescription sharp = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        sharp.MipBias = MathF.Log2(renderShare) - 1;
        _sharpSampler = Device.CreateSampler(sharp);
        return true;
    }

    /// <summary>
    /// Culls the scene's meshes against the view, marks the rows the camera sees, and finds the box round every mesh but outlines,
    /// which the sun's shadow is fitted to.
    /// </summary>
    private static void CullView(RenderContext context)
    {
        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        Span<int> visible = context.GetVisibleRoom(count);
        byte[] use = context.RowUse;
        Array.Clear(use, 0, count);
        Frustum frustum = new Frustum(context.View.ViewProjection);
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(meshes.BoundsX, 0, count);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(meshes.BoundsY, 0, count);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(meshes.BoundsZ, 0, count);
        ReadOnlySpan<float> radius = new ReadOnlySpan<float>(meshes.BoundsRadius, 0, count);
        int visibleCount = frustum.CullSpheres(x, y, z, radius, visible);
        context.VisibleCount = visibleCount;
        for (int index = 0; index < visibleCount; index++)
        {
            use[visible[index]] = InView;
        }

        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        MeshFlags[] flags = meshes.Flags;
        for (int row = 0; row < count; row++)
        {
            if ((flags[row] & MeshFlags.OutlineOnly) != 0)
            {
                continue;
            }

            Vector3 center = new Vector3(x[row], y[row], z[row]);
            Vector3 reach = new Vector3(radius[row]);
            min = Vector3.Min(min, center - reach);
            max = Vector3.Max(max, center + reach);
        }

        context.World = new Bounds(min, max);
        context.Statistics.Meshes = count;
        context.Statistics.Visible = visibleCount;
    }

    /// <summary>Finds the rows in each shadow view, one run of the caster rows a view, and marks them drawn into shadows.</summary>
    private static void CullCasters(RenderContext context)
    {
        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(meshes.BoundsX, 0, count);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(meshes.BoundsY, 0, count);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(meshes.BoundsZ, 0, count);
        ReadOnlySpan<float> radius = new ReadOnlySpan<float>(meshes.BoundsRadius, 0, count);
        byte[] use = context.RowUse;
        for (int view = 0; view < context.ShadowViewCount; view++)
        {
            ref ShadowView shadow = ref context.GetShadowView(view);
            Span<int> room = context.GetCasterRoom(count);
            Frustum frustum = new Frustum(shadow.ViewProjection);
            int found = frustum.CullSpheres(x, y, z, radius, room);
            shadow.FirstCaster = context.CasterRowCount;
            shadow.CasterCount = found;
            context.CasterRowCount += found;
            for (int index = 0; index < found; index++)
            {
                int row = room[index];
                use[row] = (byte)(use[row] | InShadow);
            }
        }
    }

    /// <summary>
    /// While the frame traces rays, marks the rows rays may meet that neither the camera nor a shadow map sees: those within the
    /// sun's shadow reach, within the reach of a traced lamp, and within the box of the probes it traces (every row while it bakes
    /// them, as a bake's rays look everywhere).
    /// </summary>
    private static void CullTraced(RenderContext context)
    {
        if (!context.RayTracing)
        {
            return;
        }

        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(meshes.BoundsX, 0, count);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(meshes.BoundsY, 0, count);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(meshes.BoundsZ, 0, count);
        ReadOnlySpan<float> radius = new ReadOnlySpan<float>(meshes.BoundsRadius, 0, count);
        MeshFlags[] flags = meshes.Flags;
        byte[] use = context.RowUse;
        if (context.HasSunReach)
        {
            // The caster rows' room past the last shadow view's run, which no view keeps.
            Span<int> room = context.GetCasterRoom(count);
            Frustum frustum = new Frustum(context.SunReach);
            int found = frustum.CullSpheres(x, y, z, radius, room);
            for (int index = 0; index < found; index++)
            {
                int row = room[index];
                if ((flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | InRays);
                }
            }
        }

        if (context.BakesProbes)
        {
            for (int row = 0; row < count; row++)
            {
                if ((flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | InRays);
                }
            }

            return;
        }

        if (context.TracesProbes)
        {
            ProbeGrid grid = context.Probes;
            Vector3 boxMax = grid.Min + grid.Size;
            for (int row = 0; row < count; row++)
            {
                Vector3 center = new Vector3(x[row], y[row], z[row]);
                Vector3 nearest = Vector3.Clamp(center, grid.Min, boxMax);
                float distance = Vector3.DistanceSquared(center, nearest);
                if (distance <= radius[row] * radius[row] && (flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | InRays);
                }
            }
        }

        ReadOnlySpan<BoundingSphere> lights = context.LightSpheres;
        for (int slot = 0; slot < context.RayShadowLampCount; slot++)
        {
            BoundingSphere reach = lights[(int)context.GetRayShadowLamp(slot)];
            for (int row = 0; row < count; row++)
            {
                float dx = x[row] - reach.Center.X;
                float dy = y[row] - reach.Center.Y;
                float dz = z[row] - reach.Center.Z;
                float touch = radius[row] + reach.Radius;
                if ((dx * dx) + (dy * dy) + (dz * dz) <= touch * touch && (flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | InRays);
                }
            }
        }
    }

    /// <summary>
    /// Lists the parts of every row the camera or a shadow sees, in row order: picks each row's level of detail (its own, or by its
    /// size on screen within the margin of the level it drew at before), notes where it stood the frame before, poses the skinned
    /// parts of a row that names a pose (or gathers them into the frame's instanced skins), and places each part's box in the world.
    /// </summary>
    private void GatherDraws(RenderContext context)
    {
        MeshInstances meshes = context.Scene.Meshes;
        int count = meshes.Count;
        CameraView view = context.View;
        byte[] use = context.RowUse;
        int[] firstDraw = context.RowFirstDraw;
        int[] drawCount = context.RowDrawCount;
        Matrix4x4[] previousWorlds = context.PreviousWorlds;
        DrawList draws = context.Draws;
        bool resets = context.ResetsHistory;
        _history.Begin(count);
        int[] poses = meshes.Pose;
        for (int row = 0; row < count; row++)
        {
            firstDraw[row] = draws.Count;
            drawCount[row] = 0;
            if (use[row] == 0)
            {
                if (poses[row] >= 0)
                {
                    _skinning.Keep(meshes.Id[row]);
                }

                continue;
            }

            MeshHandle mesh = meshes.Mesh[row];
            int levels = _meshes.GetLevelCount(mesh);
            if (levels == 0)
            {
                continue;
            }

            int id = meshes.Id[row];
            Matrix4x4 world = meshes.World[row];
            Matrix4x4 before;
            int levelBefore;
            bool known = _history.TryGetBefore(id, out before, out levelBefore);
            if (!known || resets)
            {
                before = world;
            }

            previousWorlds[row] = before;
            int level = meshes.Level[row];
            if (level >= 0)
            {
                level = Math.Min(level, levels - 1);
            }
            else
            {
                Vector3 center = new Vector3(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row]);
                float size = LevelOfDetail.SizeOnScreen(center, meshes.BoundsRadius[row], view);
                level = LevelOfDetail.Pick(size, levelBefore, levels);
            }

            _history.Keep(id, world, level);
            bool inView = (use[row] & InView) != 0;
            ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
            ReadOnlySpan<Bounds> boxes = _meshes.GetPartBoxes(mesh);
            ReadOnlySpan<int> levelParts = _meshes.GetLevelParts(mesh, level);
            ref readonly MeshBuffers buffers = ref _meshes.GetBuffers(mesh);
            PosedVertices posedVertices = new PosedVertices();
            bool posed = false;
            bool instanced = false;
            if (poses[row] >= 0 && (meshes.Flags[row] & MeshFlags.InstancedSkin) != 0)
            {
                instanced = _skinning.TryAddCopies(context, row, mesh, level, inView, world, before);
            }

            if (poses[row] >= 0 && !instanced)
            {
                posed = _skinning.TryPose(context, row, mesh, level, inView, out posedVertices);
            }

            ReadOnlySpan<PartSkin> skins = _meshes.GetSkins(mesh);
            Bounds reach = Bounds.Empty;
            if (posed)
            {
                // A pose may carry a part past its own box, so its box is the one round the row's ball, which holds the pose.
                Vector3 center = new Vector3(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row]);
                Vector3 radius = new Vector3(meshes.BoundsRadius[row]);
                reach = new Bounds(center - radius, center + radius);
            }
            for (int at = 0; at < levelParts.Length; at++)
            {
                int partNumber = levelParts[at];
                MeshPart part = parts[partNumber];
                if (part.IndexCount == 0)
                {
                    continue;
                }

                bool partSkinned = partNumber < skins.Length && skins[partNumber].IsSkinned;
                if (instanced && partSkinned)
                {
                    continue;
                }

                MaterialHandle material = meshes.GetMaterial(row, partNumber);
                int draw = draws.Add(row, partNumber, mesh, material);
                draws.Master[draw] = _materials.GetMaster(material);
                draws.MaterialFlags[draw] = _materials.GetFlags(material);
                draws.Indices[draw] = buffers.Indices;
                draws.FirstIndex[draw] = part.FirstIndex;
                draws.IndexCount[draw] = part.IndexCount;
                draws.InView[draw] = inView;
                draws.Casts[draw] = (draws.MaterialFlags[draw] & MaterialFlags.Transparent) == 0 && (meshes.Flags[row] & MeshFlags.OutlineOnly) == 0;
                bool partPosed = posed && partSkinned;
                draws.Posed[draw] = partPosed;
                if (partPosed)
                {
                    draws.Positions[draw] = posedVertices.Positions;
                    draws.PreviousPositions[draw] = posedVertices.PreviousPositions;
                    draws.Attributes[draw] = posedVertices.Attributes;
                    draws.Box[draw] = reach;
                }
                else
                {
                    draws.Positions[draw] = buffers.PositionsIndex;
                    draws.PreviousPositions[draw] = buffers.PositionsIndex;
                    draws.Attributes[draw] = buffers.AttributesIndex;
                    draws.Box[draw] = boxes[partNumber].Transform(world);
                }
            }

            drawCount[row] = draws.Count - firstDraw[row];
        }
    }

    /// <summary>Moves the renderer's time on by the time since the last frame, at most <see cref="MaxTimeStep"/>, so a stall doesn't jump it.</summary>
    private float Advance()
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastTimestamp != 0)
        {
            TimeSpan elapsed = Stopwatch.GetElapsedTime(_lastTimestamp, now);
            _time += Math.Min(elapsed.TotalSeconds, MaxTimeStep);
        }

        _lastTimestamp = now;
        return (float)_time;
    }
}

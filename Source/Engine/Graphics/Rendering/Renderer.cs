using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Rendering.Coats;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Rendering.Sky;
using Straylight.Engine.Graphics.Rendering.Water;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Graphics.Upscaling;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Rendering;

/// <summary>
/// Draws one view of a <see cref="RenderScene"/>: culls its meshes, picks each one's level of detail and lists the parts to draw,
/// gathers its lights, writes the frame's data, then records its passes in a fixed order, each a field of its own: the depth and
/// G-buffer, the screen shadows, the lighting into HDR and the post-processing into the output, graded as the <see cref="Mood"/>
/// says; passes added from above the Engine follow them.
/// </summary>
public sealed class Renderer : IDisposable
{
    private static readonly Vector4 Background = new Vector4(0, 0, 0, 1);

    // What a row is drawn for this frame, in RenderContext.RowUse.

    // Recent frames whose GPU timers wait to be read, a few more than frames are ever in flight.
    private const int TimedFrames = 8;

    public readonly GraphicsDevice Device;

    /// <summary>The format of the color targets it draws into.</summary>
    public readonly PixelFormat ColorFormat;

    /// <summary>What each step of its frames took, while <see cref="Profiling"/> is on.</summary>
    public readonly RenderProfile Profile;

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
    private readonly TransitionPass _transition;
    private readonly DebugViewPass _debugView;
    private readonly SkinningPass _skinning;
    private readonly RayTracingPass _rayTracing;
    private readonly ShadowRayPass _shadowRays;
    private readonly ProbePass _probes;
    private readonly InstancingPass _instancing;
    private readonly TouchPass _touches;
    private readonly LightCullPass _lightCull;
    private readonly DecalPass _decals;
    private readonly CoatPass _coats;
    private readonly TransparentPass _transparent;
    private readonly WaterPass _water;
    private readonly DepthFadePass _depthFade;
    private readonly UpscalePass _upscale;
    private readonly PostProcessPass _post;
    private readonly Cmaa2Pass _cmaa2;
    private readonly CoveragePass _coverage;
    private bool _coverageTold;
    private readonly JitterSequence _jitter = new JitterSequence();
    private Upscaler? _upscaler;
    private UpscalerDescription _refusedUpscaling;
    private bool _upscalingRefused;
    private bool _upscalingTold;
    private GpuSampler? _materialSampler;
    private float _materialBias;
    private int _materialAnisotropy;
    private float _sharpBias;
    private readonly List<IRenderPass> _added = new List<IRenderPass>();
    private readonly List<int> _addedRows = new List<int>();

    // The command lists recent frames were timed in, which of their recordings, and where the frame's timers start and how many they
    // are: their timings come back when the list is begun again.
    private readonly CommandList?[] _timedLists = new CommandList?[TimedFrames];
    private readonly int[] _timedRecordings = new int[TimedFrames];
    private readonly int[] _timedFirst = new int[TimedFrames];
    private readonly int[] _timedCount = new int[TimedFrames];
    private int _nextTimed;
    private bool _profiling;
    private long _lap;

    /// <summary>The step the frame last finished, for the log when the device is lost.</summary>
    private int _lastStep;
    private readonly ColorTarget[] _clear = new ColorTarget[1];
    private uint _cuts;
    private bool _drawn;
    private readonly LogCategory _log;

    // The last camera and mood that were whole, which a frame given odd ones is drawn with.
    private readonly LightingMood _wholeMood = new LightingMood();
    private CameraSetup _wholeCamera;
    private bool _hasWholeCamera;
#if DEBUG
    private bool _drew;
    private ulong _drewAfter;
#endif
    private bool _oddTold;

    internal Renderer(GraphicsDevice device, ResourceManager resources, ShaderLibrary shaders, MeshTable meshes, MaterialTable materials, TextureTable textures, PixelFormat colorFormat, int framesInFlight, LogCategory log)
    {
        Device = device;
        _log = log;
        ColorFormat = colorFormat;
        Profile = new RenderProfile(RenderProfile.DefaultWindow, RenderSteps.Names);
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
        _context.Runs = new DrawRuns(device, framesInFlight, _context.Statistics);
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
        _transition = new TransitionPass(device, shaders, colorFormat);
        _debugView = new DebugViewPass(device, shaders, colorFormat);
        _skinning = new SkinningPass(device, shaders, meshes, _history, framesInFlight);
        _rayTracing = new RayTracingPass(device, meshes, _skinning, framesInFlight);
        _shadowRays = new ShadowRayPass(device, shaders);
        _probes = new ProbePass(device, shaders, log);
        _instancing = new InstancingPass(device, shaders, meshes, materials, framesInFlight);
        _touches = new TouchPass(device, shaders, framesInFlight);
        _lightCull = new LightCullPass(device, shaders, framesInFlight);
        _decals = new DecalPass(device, shaders, framesInFlight);
        _coats = new CoatPass(device);
        _transparent = new TransparentPass(device, shaders, resources, materials);
        _water = new WaterPass(device, shaders, framesInFlight);
        _depthFade = new DepthFadePass(device, shaders);
        _upscale = new UpscalePass(device, shaders);
        _post = new PostProcessPass(device, shaders, colorFormat, framesInFlight);
        _cmaa2 = new Cmaa2Pass(device, shaders, colorFormat);
        _coverage = new CoveragePass(device, shaders, materials);
    }

    /// <summary>How the scene is lit and graded.</summary>
    public LightingMood Mood { get; set; } = new LightingMood();

    /// <summary>Whether point and spot lights light the scene; switch it off to judge the sun and ambient light alone.</summary>
    public bool LocalLights { get; set; } = true;

    /// <summary>What the frame shows: the lit scene, or one of the G-buffer's targets or the depth in its place.</summary>
    public DebugView DebugView { get; set; }

    /// <summary>How far the line drawn round an outlined mesh reaches from its silhouette, in output pixels.</summary>
    public int OutlineWidth { get; set; } = 2;

    /// <summary>What lies over the picture between two shots: a held picture dissolving away and a colour faded over it.</summary>
    public ScreenTransition Transition;

    /// <summary>Whether a picture is held for a dissolve, from a <see cref="HoldPicture"/> until a frame draws with no dissolve.</summary>
    public bool HoldsPicture
    {
        get
        {
            return _transition.Holds;
        }
    }

    /// <summary>The most joints that move a skinned vertex, 1 to 8; a skin made with more uses its strongest, and far levels half as many a level.</summary>
    public int MaxSkinWeights { get; set; } = SkinningPass.MostWeights;

    /// <summary>
    /// Whether frames trace rays where the device has ray queries: the shadows of the sun and of the three shadow-casting lamps nearest the focus,
    /// and the ambient light's occlusion, in place of shadow maps and screen shadows; on by default.
    /// </summary>
    public bool RayTracing { get; set; } = true;

    /// <summary>The most <see cref="Anisotropy"/> a renderer asks of the GPU.</summary>
    public const int MostAnisotropy = 16;

    /// <summary>
    /// The most texels a material's textures are blended from along the view's slant (anisotropic filtering), 1 to 16 and 8 by
    /// default, so a floor seen at a slant stays sharp along the view; 1 filters plainly, as does a GPU without the feature.
    /// </summary>
    public int Anisotropy { get; set; } = 8;

    /// <summary>
    /// The megabytes of ray structures kept for mesh parts no frame traces now, 256 by default: a part that comes back within it is
    /// traced without a build, and past it the longest unused are released first.
    /// </summary>
    public int RayStructureBudget { get; set; } = (int)(MeshStructures.DefaultBudget >> 20);

    /// <summary>
    /// How the view's staircases are smoothed: not at all, by CMAA2 on the graded picture, or by DLSS, which draws at the output's
    /// size (DLAA) or at about two thirds of it and upscales (Quality), or by MSAA 4x (<see cref="CoveragePass"/>) with CMAA2
    /// after it. A DLSS choice the device has no DLSS for, or DLSS failed for, draws with CMAA2, and so does MSAA 4x on a device
    /// without depth targets of four samples, told once.
    /// </summary>
    public AntiAliasing AntiAliasing { get; set; }

    /// <summary>
    /// Moves the picture by parts of a pixel, right and down, while no upscaler draws the view: pictures drawn with shifts spread
    /// over the pixel sum to a supersampled one, the reference anti-aliasing is judged by, which moving an orthographic camera
    /// cannot give as its view steps in whole pixels.
    /// </summary>
    public Vector2 SampleShift { get; set; }

    /// <summary>Whether DLSS Ray Reconstruction denoises the traced shadows and occlusion while it upscales a frame that traces rays, in place of the renderer's own filter; on by default, where the device has it.</summary>
    public bool RayReconstruction { get; set; } = true;

    /// <summary>The bytes of GPU memory CMAA2 holds now; none while it does not draw.</summary>
    internal long SmoothingMemory
    {
        get { return _cmaa2.Memory; }
    }

    /// <summary>The bytes of GPU memory MSAA 4x holds now beside CMAA2's, its samples' depth and the picture it resolves into; none while it is not the choice.</summary>
    internal long CoverageMemory
    {
        get
        {
            long depth = _coverage.Memory;
            return depth + (depth / 2);
        }
    }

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

    internal WaterPass WaterPass
    {
        get { return _water; }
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

    /// <summary>
    /// Whether the view goes down into the reliefs of materials that have depth (their <c>parallax</c>), with shadows and hollows of
    /// their own; on by default. Off, they tilt the light alone, and every surface is drawn by the plain shaders.
    /// </summary>
    public bool Parallax { get; set; } = true;

    /// <summary>Whether the scene's decals are drawn; on by default.</summary>
    public bool Decals { get; set; } = true;

    /// <summary>Whether what is painted on the scene's meshes is drawn; on by default.</summary>
    public bool Coats { get; set; } = true;

    /// <summary>Whether the canvas the mood names is drawn; on by default, and the editor's viewport can leave it out.</summary>
    public bool Canvas { get; set; } = true;

    /// <summary>Whether the depth fade is drawn; on by default.</summary>
    public bool DepthFades { get; set; } = true;

    /// <summary>The depth fade drawn in place of the mood's, such as a camera preview's in an editor; null draws the mood's.</summary>
    public DepthFade? DepthFade { get; set; }

    /// <summary>
    /// The world point the picture is about: the depth fade is measured from it, plants fade before it, rain falls and fog drifts round it,
    /// and what is near it is traced and drawn finest. Null takes the camera's place.
    /// </summary>
    public Vector3? Focus { get; set; }

    /// <summary>How far from <see cref="Focus"/>, in metres across the picture, what it is about reaches, so far nothing before it hides it.</summary>
    public float FocusReach { get; set; } = 1;

    /// <summary>Whether the scene's water is drawn; on by default.</summary>
    public bool Water { get; set; } = true;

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

    /// <summary>Times each frame's steps into <see cref="Profile"/>, on the CPU and, with GPU timers round its passes, on the GPU.</summary>
    public bool Profiling { get; set; }

    /// <summary>A pass from above the Engine, drawn after the built-in ones, such as the editor's grid and overlay; the renderer disposes it.</summary>
    public void AddPass(IRenderPass pass)
    {
        _added.Add(pass);
        int row = Profile.Row(pass.Name);
        _addedRows.Add(row);
    }

    /// <summary>Takes an added pass out, without disposing it; false when it was not added.</summary>
    public bool RemovePass(IRenderPass pass)
    {
        int index = _added.IndexOf(pass);
        if (index < 0)
        {
            return false;
        }

        _added.RemoveAt(index);
        _addedRows.RemoveAt(index);
        return true;
    }

    /// <summary>Draws the scene from its first camera into the color target, or clears it without one; leaves it in the RenderTarget state.</summary>
    public void Render(CommandList commands, RenderScene scene, GpuTexture colorTarget)
    {
        if (Device.IsLost)
        {
            return;
        }

        if (scene.CameraCount == 0)
        {
            Clear(commands, colorTarget);
            return;
        }

        Render(commands, scene, colorTarget, scene.Cameras[0]);
    }

    /// <summary>
    /// Draws the scene through the given camera; leaves the target in the RenderTarget state. With the device lost it draws nothing,
    /// and a device lost while it draws ends the picture there, logged with the step it was at, without an exception. A camera or
    /// a mood that is not whole (see <see cref="CameraSetup.IsWhole"/> and <see cref="LightingMood.IsWhole"/>) gives way to the last
    /// whole one, a row of a table with a number that is not finite is left out, and <see cref="RenderContext.Odd"/> counts them.
    /// </summary>
    public void Render(CommandList commands, RenderScene scene, GpuTexture colorTarget, in CameraSetup camera)
    {
        if (Device.IsLost)
        {
            return;
        }

        OddNumbers odd = _context.Odd;
        odd.Reset();
        bool whole = camera.IsWhole;
        if (whole)
        {
            _wholeCamera = camera;
            _hasWholeCamera = true;
        }
        else
        {
            odd.Cameras = 1;
        }

        if (!_hasWholeCamera)
        {
            Clear(commands, colorTarget);
            TellOdd(odd);
            return;
        }

        try
        {
            if (whole)
            {
                RenderView(commands, scene, colorTarget, camera);
            }
            else
            {
                RenderView(commands, scene, colorTarget, _wholeCamera);
            }
        }
        catch (GraphicsException) when (Device.IsLost)
        {
            string step = RenderSteps.Names[_lastStep];
            _log.Write(LogLevel.Error, "The renderer was past its step '" + step + "' when the device was lost; the picture is not finished.");
        }

        TellOdd(odd);
    }

    private void Clear(CommandList commands, GpuTexture colorTarget)
    {
        commands.Barrier(colorTarget, ResourceState.RenderTarget);
        _clear[0] = new ColorTarget(colorTarget, LoadAction.Clear, Background);
        commands.BeginRendering(_clear);
        commands.EndRendering();
    }

    // Tells once of a frame's odd numbers, until a frame comes without any.
    private void TellOdd(OddNumbers odd)
    {
        if (odd.Total == 0)
        {
            _oddTold = false;
            return;
        }

        if (_oddTold || !_log.IsOn(LogLevel.Warning))
        {
            return;
        }

        _oddTold = true;
        string text = odd.Describe();
        _log.Write(LogLevel.Warning, text);
    }

    /// <summary>Keeps the next picture drawn, before its transition, for the frames after it to dissolve from.</summary>
    public void HoldPicture()
    {
        _transition.Hold();
    }

    /// <summary>
    /// The last picture drawn as a small one so many pixels high, without its outlines, transition or passes added (so without an
    /// interface); null before the first. It waits for the GPU, so it is for a moment that has time, such as a save, and never
    /// called while a frame is recorded.
    /// </summary>
    public SmallPicture? TakePicture(int height)
    {
        if (!_drawn || Device.IsLost)
        {
            return null;
        }

        TextureDescription drawn = new TextureDescription(_targets.OutputWidth, _targets.OutputHeight, ColorFormat, TextureUsage.RenderTarget | TextureUsage.CopySource);
        drawn.Name = "Small picture";
        int width = Math.Clamp((int)((long)height * drawn.Width / drawn.Height), 1, height * 4);
        return SmallPicture.Take(Device, _post, in drawn, width, height);
    }

    public void Dispose()
    {
        for (int index = 0; index < _added.Count; index++)
        {
            _added[index].Dispose();
        }

        _added.Clear();
        _cmaa2.Dispose();
        _coverage.Dispose();
        _post.Dispose();
        _upscale.Dispose();
        if (_upscaler != null)
        {
            _upscaler.Dispose();
        }

        if (_materialSampler != null)
        {
            _materialSampler.Dispose();
        }

        _depthFade.Dispose();
        _beams.Dispose();
        _weather.Dispose();
        _outlines.Dispose();
        _transition.Dispose();
        _debugView.Dispose();
        _instancing.Dispose();
        _touches.Dispose();
        _probes.Dispose();
        _shadowRays.Dispose();
        _rayTracing.Dispose();
        _skinning.Dispose();
        _context.Runs.Dispose();
        _fog.Dispose();
        _lightCull.Dispose();
        _decals.Dispose();
        _transparent.Dispose();
        _water.Dispose();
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
        bool profiling = Profiling;
        _profiling = profiling;
        long frameStart = 0;
        int firstTimer = 0;
        if (profiling)
        {
            ReadTimers(commands);
            frameStart = Stopwatch.GetTimestamp();
            _lap = frameStart;
            firstTimer = commands.TimerCount;
            commands.BeginTimer(RenderProfile.FrameTimer);
        }

        int width = colorTarget.Description.Width;
        int height = colorTarget.Description.Height;
        bool rayTracing = RayTracing && (Device.Features & GraphicsFeatures.RayQueries) != 0;
        bool newUpscaler = EnsureUpscaler(width, height, rayTracing);
        int renderWidth = width;
        int renderHeight = height;
        Vector2 jitter = Vector2.Zero;
        float materialBias = 0;
        bool denoises = false;
        Upscaler? upscaler = _upscaler;
        if (upscaler != null)
        {
            renderWidth = upscaler.RenderWidth;
            renderHeight = upscaler.RenderHeight;
            denoises = upscaler.Description.Denoises;
            int phases = JitterSequence.Phases(renderWidth, width, denoises);
            jitter = _jitter.Next(phases);
            materialBias = _sharpBias;
        }

        if (upscaler == null)
        {
            jitter = SampleShift;
        }

        GpuSampler materialSampler = EnsureMaterialSampler(materialBias);

        bool upscaled = upscaler != null;
        bool covered = AntiAliasing == AntiAliasing.Msaa4x && HasFourSamples();
        bool newTargets = _targets.Ensure(renderWidth, renderHeight, width, height, upscaled || covered);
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
        statistics.EdgesSmoothed = !upscaled && AntiAliasing != AntiAliasing.Off;
        statistics.Covered = covered;
        statistics.Denoised = denoises;
        context.Camera = camera;
        context.View = CameraView.Create(camera, width, height);
        OddNumbers odd = context.Odd;
        LightingMood mood = Mood;
        if (mood.IsWhole())
        {
            _wholeMood.CopyFrom(mood);
        }
        else
        {
            odd.Moods = 1;
            mood = _wholeMood;
        }

        context.Mood = mood;
        context.LocalLights = LocalLights;
        context.GpuLightClusters = GpuLightClusters;
        context.RayTracing = rayTracing;
        context.LightsByProbes = Probes;
        context.LiveProbes = LiveProbes;
        context.MaxSkinWeights = Math.Clamp(MaxSkinWeights, 1, SkinningPass.MostWeights);
        context.FlatLook = FlatLook;
        context.Parallax = Parallax;
        context.DrawsDecals = Decals;
        context.DrawsCoats = Coats;
        context.DrawsWater = Water && !FlatLook;
        context.Sky = Sky;
        context.Canvas = TextureHandle.None;
        if (Canvas)
        {
            context.Canvas = mood.Canvas;
        }

        context.DepthFade = new DepthFade();
        if (DepthFades)
        {
            DepthFade? own = DepthFade;
            if (!own.HasValue)
            {
                context.DepthFade = mood.ToDepthFade();
            }
            else if (own.Value.IsWhole)
            {
                context.DepthFade = own.Value;
            }
            else
            {
                odd.Settings++;
            }
        }

        Vector3? focus = Focus;
        context.HasFocus = focus.HasValue;
        context.Focus = focus.GetValueOrDefault();
        context.FocusReach = FocusReach;
        if (!Finite.Is(context.Focus) || !(FocusReach > 0) || !float.IsFinite(FocusReach))
        {
            context.HasFocus = false;
            odd.Settings++;
        }

#if DEBUG
        // Each draw moves the frame's buffers on to the next of the frames in flight, so a second draw before the frame is sent
        // would write what the GPU may still read from the frame before.
        ulong sent = Device.SubmittedValue;
        if (_drew && sent == _drewAfter)
        {
            throw new InvalidOperationException("A renderer draws once in a frame; a second view in the same frame needs a renderer of its own.");
        }

        _drew = true;
        _drewAfter = sent;
#endif
        context.Time = (float)scene.Time;
        context.FrameSlot = _frameData.Advance();
        context.Runs.Begin();
        Lap(RenderSteps.Setup);

        CullView(context);
        _instancing.Cull(context);
        Lap(RenderSteps.Culling);
        _water.FindEye(context);
        _lightGather.Prepare(context);
        Lap(RenderSteps.Lights);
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

        Lap(RenderSteps.Probes);
        PickLevels(context);
        _shadows.Plan(context);
        CullTraced(context);
        WaterPass.CullMirrored(context);
        Lap(RenderSteps.Culling);
        _skinning.Prepare(context);
        Lap(RenderSteps.Skinning);
        GatherDraws(context);
        _skinning.AddDraws(context);
        _instancing.AddDraws(context);
        _touches.Prepare(context);
        Lap(RenderSteps.Draws);
        _decals.Prepare(context);
        _coats.Prepare(context);
        Lap(RenderSteps.Decals);
        _rayTracing.StructureBudget = (long)Math.Max(RayStructureBudget, 0) << 20;
        _rayTracing.Prepare(context);
        Lap(RenderSteps.RayTracing);
        _shadowRays.Prepare(context);
        Lap(RenderSteps.ShadowRays);
        _water.Prepare(context);
        Lap(RenderSteps.Water);
        _transparent.Prepare(context);
        Lap(RenderSteps.Glass);
        _lightCull.Prepare(context);
        Lap(RenderSteps.LightCulling);
        _fog.Prepare(context);
        Lap(RenderSteps.Fog);
        _beams.Prepare(context);
        Lap(RenderSteps.Beams);
        _weather.Prepare(context);
        Lap(RenderSteps.Weather);
        _upscale.Prepare(context);
        Lap(RenderSteps.Upscale);
        for (int index = 0; index < _added.Count; index++)
        {
            _added[index].Prepare(context);
            Lap(_addedRows[index]);
        }

        GpuBuffer frame = _frameData.Write(context);
        context.FrameBuffer = frame.BindlessIndex;
        Lap(RenderSteps.FrameData);

        RecordPasses(context, commands);
        if (profiling)
        {
            commands.EndTimer();
            KeepTimers(commands, firstTimer);
            long frameEnd = Stopwatch.GetTimestamp();
            Profile.AddFrame(frameEnd - frameStart);
            Profile.EndFrame();
        }
    }

    /// <summary>Records the passes in their fixed order, then the added ones, each in a GPU timer of its own while profiling.</summary>
    private void RecordPasses(RenderContext context, CommandList commands)
    {
        BeginStep(commands, RenderSteps.Skinning);
        _skinning.Execute(context);
        EndStep(commands, RenderSteps.Skinning);
        BeginStep(commands, RenderSteps.RayTracing);
        _rayTracing.Execute(context);
        EndStep(commands, RenderSteps.RayTracing);
        BeginStep(commands, RenderSteps.Probes);
        _probes.Execute(context);
        EndStep(commands, RenderSteps.Probes);
        BeginStep(commands, RenderSteps.LightCulling);
        _lightCull.Execute(context);
        EndStep(commands, RenderSteps.LightCulling);
        BeginStep(commands, RenderSteps.Decals);
        _decals.Execute(context);
        EndStep(commands, RenderSteps.Decals);
        BeginStep(commands, RenderSteps.Instancing);
        _instancing.Execute(context);
        _touches.Execute(context);
        EndStep(commands, RenderSteps.Instancing);
        BeginStep(commands, RenderSteps.WaterSimulation);
        _water.Simulate(context);
        EndStep(commands, RenderSteps.WaterSimulation);
        BeginStep(commands, RenderSteps.Shadows);
        _shadows.Execute(context);
        EndStep(commands, RenderSteps.Shadows);
        BeginStep(commands, RenderSteps.Geometry);
        _geometry.Execute(context);
        EndStep(commands, RenderSteps.Geometry);
        bool covered = context.Statistics.Covered;
        BeginStep(commands, RenderSteps.Coverage);
        if (covered)
        {
            _coverage.Draw(context);
        }
        else
        {
            _coverage.Release();
        }

        EndStep(commands, RenderSteps.Coverage);
        if (context.RayShadows == null)
        {
            BeginStep(commands, RenderSteps.ScreenShadows);
            _screenShadows.Execute(context);
            EndStep(commands, RenderSteps.ScreenShadows);
        }

        BeginStep(commands, RenderSteps.ShadowRays);
        _shadowRays.Execute(context);
        EndStep(commands, RenderSteps.ShadowRays);
        BeginStep(commands, RenderSteps.Fog);
        _fog.Execute(context);
        EndStep(commands, RenderSteps.Fog);
        BeginStep(commands, RenderSteps.Lighting);
        _lighting.Execute(context);
        EndStep(commands, RenderSteps.Lighting);
        BeginStep(commands, RenderSteps.Sky);
        _sky.Execute(context);
        EndStep(commands, RenderSteps.Sky);
        BeginStep(commands, RenderSteps.Water);
        _water.Execute(context);
        EndStep(commands, RenderSteps.Water);
        BeginStep(commands, RenderSteps.Glass);
        _transparent.Execute(context);
        EndStep(commands, RenderSteps.Glass);
        BeginStep(commands, RenderSteps.Weather);
        _weather.Execute(context);
        EndStep(commands, RenderSteps.Weather);
        BeginStep(commands, RenderSteps.Beams);
        _beams.Execute(context);
        EndStep(commands, RenderSteps.Beams);
        BeginStep(commands, RenderSteps.DepthFade);
        _depthFade.Execute(context);
        EndStep(commands, RenderSteps.DepthFade);
        BeginStep(commands, RenderSteps.Underwater);
        _water.DrawUnder(context);
        EndStep(commands, RenderSteps.Underwater);
        BeginStep(commands, RenderSteps.Upscale);
        _upscale.Execute(context);
        if (covered)
        {
            _coverage.Resolve(context);
        }

        EndStep(commands, RenderSteps.Upscale);
        BeginStep(commands, RenderSteps.Post);
        GpuTexture graded = context.ColorTarget;
        bool smooths = context.Statistics.EdgesSmoothed;
        if (smooths)
        {
            graded = _cmaa2.Prepare(context.Width, context.Height);
        }
        else
        {
            _cmaa2.Release();
        }

        _post.Execute(context, graded);
        EndStep(commands, RenderSteps.Post);

        // Outlines go into the picture CMAA2 smooths, so their staircases go with the rest; over a debug view they are drawn last, as it is.
        bool smoothOutlines = smooths && DebugView == DebugView.Lit;
        if (smoothOutlines)
        {
            BeginStep(commands, RenderSteps.Outlines);
            _outlines.Execute(context, OutlineWidth, graded);
            EndStep(commands, RenderSteps.Outlines);
        }

        BeginStep(commands, RenderSteps.AntiAliasing);
        if (smooths)
        {
            _cmaa2.Execute(commands, context.ColorTarget);
        }

        EndStep(commands, RenderSteps.AntiAliasing);
        BeginStep(commands, RenderSteps.DebugView);
        _debugView.Execute(context, DebugView);
        EndStep(commands, RenderSteps.DebugView);
        if (!smoothOutlines)
        {
            BeginStep(commands, RenderSteps.Outlines);
            _outlines.Execute(context, OutlineWidth, context.ColorTarget);
            EndStep(commands, RenderSteps.Outlines);
        }

        BeginStep(commands, RenderSteps.Transition);
        // A transition that is not whole is passed over for the frame, which keeps a picture held for a dissolve.
        if (Transition.IsWhole)
        {
            _transition.Execute(context, in Transition);
        }
        else
        {
            context.Odd.Settings++;
        }

        EndStep(commands, RenderSteps.Transition);
        for (int index = 0; index < _added.Count; index++)
        {
            int row = _addedRows[index];
            BeginStep(commands, row);
            _added[index].Execute(context);
            EndStep(commands, row);
        }
    }

    /// <summary>While profiling, adds the CPU time since the last lap to the step's row and starts the next lap.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Lap(int row)
    {
        _lastStep = row;
        if (!_profiling)
        {
            return;
        }

        long now = Stopwatch.GetTimestamp();
        Profile.AddCpu(row, now - _lap);
        _lap = now;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void BeginStep(CommandList commands, int row)
    {
        if (_profiling && row >= 0)
        {
            string name = Profile.NameOf(row);
            commands.BeginTimer(name);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EndStep(CommandList commands, int row)
    {
        if (_profiling && row >= 0)
        {
            commands.EndTimer();
        }

        Lap(row);
    }

    /// <summary>
    /// Adds the GPU timings of the frames last timed in this command list, now that it was begun again and holds those of its last
    /// submission, and forgets them; a frame timed in this very recording waits for the next.
    /// </summary>
    private void ReadTimers(CommandList commands)
    {
        int recording = commands.Recordings;
        ReadOnlySpan<GpuTiming> timings = commands.Timings;
        for (int slot = 0; slot < TimedFrames; slot++)
        {
            if (_timedLists[slot] != commands)
            {
                continue;
            }

            int recorded = _timedRecordings[slot];
            if (recorded == recording)
            {
                continue;
            }

            int first = _timedFirst[slot];
            int count = _timedCount[slot];
            if (recorded + 1 == recording && first + count <= timings.Length)
            {
                ReadOnlySpan<GpuTiming> frame = timings.Slice(first, count);
                Profile.AddGpu(frame);
            }

            _timedLists[slot] = null;
        }
    }

    /// <summary>Notes where this frame's timers are in the command list, to read them when it comes round again.</summary>
    private void KeepTimers(CommandList commands, int firstTimer)
    {
        int count = commands.TimerCount - firstTimer;
        if (count <= 0)
        {
            return;
        }

        int slot = _nextTimed;
        _nextTimed = (slot + 1) % TimedFrames;
        _timedLists[slot] = commands;
        _timedRecordings[slot] = commands.Recordings;
        _timedFirst[slot] = firstTimer;
        _timedCount[slot] = count;
    }

    /// <summary>
    /// Makes an upscaler, with a sampler sharpening textures by its mip bias, when the mode, the output's size or whether it
    /// denoises the frame's traced rays changed, or drops them while upscaling is off or the device has no DLSS; says whether it
    /// made one. An upscaler DLSS failed for is dropped, with one error in the log, and the view is drawn at the output's size
    /// until what is asked of DLSS changes (the mode, the output's size, whether it denoises), when it is tried again.
    /// </summary>
    private bool EnsureUpscaler(int width, int height, bool rayTracing)
    {
        UpscaleMode mode = UpscaleMode.Off;
        if (AntiAliasing == AntiAliasing.DlssQuality)
        {
            mode = UpscaleMode.Quality;
        }
        else if (AntiAliasing == AntiAliasing.Dlaa)
        {
            mode = UpscaleMode.Dlaa;
        }

        GraphicsFeatures features = Device.Features;
        if ((features & GraphicsFeatures.Dlss) == 0)
        {
            mode = UpscaleMode.Off;
        }

        if (mode == UpscaleMode.Off)
        {
            _upscalingTold = false;
        }

        bool denoises = mode != UpscaleMode.Off && rayTracing && RayReconstruction && (features & GraphicsFeatures.RayReconstruction) != 0;
        UpscalerDescription description = new UpscalerDescription(mode, width, height);
        description.Denoises = denoises;
        Upscaler? existing = _upscaler;
        if (existing != null && existing.Failed)
        {
            RefuseUpscaling(existing);
        }
        else if (existing != null && existing.Frames > 0)
        {
            _upscalingTold = false;
        }

        if (_upscalingRefused)
        {
            if (_refusedUpscaling.Equals(description))
            {
                mode = UpscaleMode.Off;
                description = new UpscalerDescription(mode, width, height);
            }
            else
            {
                _upscalingRefused = false;
            }
        }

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
            DropUpscaler();
        }

        if (mode == UpscaleMode.Off)
        {
            return false;
        }

        Upscaler made = Device.CreateUpscaler(description)!;
        _upscaler = made;
        if (made.Failed)
        {
            RefuseUpscaling(made);
            DropUpscaler();
            return false;
        }

        float renderShare = (float)made.RenderWidth / width;
        _sharpBias = MathF.Log2(renderShare) - 1;
        return true;
    }

    /// <summary>
    /// The sampler materials are read with: linear, repeating, blending up to <see cref="Anisotropy"/> texels along a slant, and with
    /// the mip bias an upscaled frame wants. Made anew only when one of the two changes.
    /// </summary>
    private GpuSampler EnsureMaterialSampler(float mipBias)
    {
        int anisotropy = Math.Clamp(Anisotropy, 1, MostAnisotropy);
        GpuSampler? sampler = _materialSampler;
        if (sampler != null && _materialBias == mipBias && _materialAnisotropy == anisotropy)
        {
            return sampler;
        }

        if (sampler != null)
        {
            sampler.Dispose();
        }

        SamplerDescription description = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        description.MipBias = mipBias;
        description.Anisotropy = anisotropy;
        sampler = Device.CreateSampler(description);
        _materialSampler = sampler;
        _materialBias = mipBias;
        _materialAnisotropy = anisotropy;
        return sampler;
    }

    private void DropUpscaler()
    {
        _upscaler!.Dispose();
        _upscaler = null;
    }

    /// <summary>Whether the device draws depth at four samples a pixel; says once, while MSAA 4x is the choice, that it does not.</summary>
    private bool HasFourSamples()
    {
        if ((Device.Features & GraphicsFeatures.FourSamples) != 0)
        {
            return true;
        }

        if (!_coverageTold)
        {
            _coverageTold = true;
            _log.Write(LogLevel.Warning, "This GPU draws no depth of four samples a pixel: MSAA 4x is drawn as CMAA 2.");
        }

        return false;
    }

    /// <summary>
    /// Keeps what DLSS failed for, so it is not asked for the same again, and says so once until DLSS has upscaled a frame again or
    /// upscaling was switched off.
    /// </summary>
    private void RefuseUpscaling(Upscaler failed)
    {
        _refusedUpscaling = failed.Description;
        _upscalingRefused = true;
        if (_upscalingTold)
        {
            return;
        }

        _upscalingTold = true;
        string text = failed.Failure + " The view is drawn at the output's size without DLSS until the mode or the output's size changes.";
        _log.Write(LogLevel.Error, text);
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
            use[visible[index]] = RenderContext.InView;
        }

        // The rows' balls take any number the level above writes. Four passes over the arrays tell whether all are finite, as
        // they nearly always are; only a frame with one that is not checks row by row, here and as its draws are gathered.
        bool whole = Finite.Is(x) && Finite.Is(y) && Finite.Is(z) && Finite.Is(radius);
        context.OddBalls = !whole;
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        MeshFlags[] flags = meshes.Flags;
        OddNumbers odd = context.Odd;
        for (int row = 0; row < count; row++)
        {
            Vector3 center = new Vector3(x[row], y[row], z[row]);
            Vector3 reach = new Vector3(radius[row]);
            if (!whole && (!Finite.Is(center) || !Finite.Is(reach)))
            {
                odd.Meshes++;
                continue;
            }

            if ((flags[row] & MeshFlags.OutlineOnly) != 0)
            {
                continue;
            }

            min = Vector3.Min(min, center - reach);
            max = Vector3.Max(max, center + reach);
        }

        context.World = new Bounds(min, max);
        context.Statistics.Meshes = count;
        context.Statistics.Visible = visibleCount;
    }

    /// <summary>
    /// Picks each row's level of detail, its own or by its size on screen within the margin of the level it had before. Every row's,
    /// as a caster out of the view that comes near draws its shadow again.
    /// </summary>
    private void PickLevels(RenderContext context)
    {
        MeshInstances meshes = context.Scene.Meshes;
        CameraView view = context.View;
        sbyte[] picked = context.RowLevel;
        for (int row = 0; row < meshes.Count; row++)
        {
            int levels = _meshes.GetLevelCount(meshes.Mesh[row]);
            int level = meshes.Level[row];
            if (levels <= 1)
            {
                level = levels - 1;
            }
            else if (level >= 0)
            {
                level = Math.Min(level, levels - 1);
            }
            else
            {
                Vector3 center = new Vector3(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row]);
                float size = LevelOfDetail.SizeOnScreen(center, meshes.BoundsRadius[row], view);
                level = LevelOfDetail.Pick(size, picked[row], levels);
            }

            picked[row] = (sbyte)level;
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
                    use[row] = (byte)(use[row] | RenderContext.InRays);
                }
            }
        }

        if (context.BakesProbes)
        {
            for (int row = 0; row < count; row++)
            {
                if ((flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | RenderContext.InRays);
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
                    use[row] = (byte)(use[row] | RenderContext.InRays);
                }
            }
        }

        ReadOnlySpan<BoundingSphere> lights = context.LightSpheres;
        for (int slot = 0; slot < ShadowRayPass.LampSlots; slot++)
        {
            uint lamp = context.GetRayShadowLamp(slot);
            if (lamp == GpuLight.None)
            {
                continue;
            }

            BoundingSphere reach = lights[(int)lamp];
            for (int row = 0; row < count; row++)
            {
                float dx = x[row] - reach.Center.X;
                float dy = y[row] - reach.Center.Y;
                float dz = z[row] - reach.Center.Z;
                float touch = radius[row] + reach.Radius;
                if ((dx * dx) + (dy * dy) + (dz * dz) <= touch * touch && (flags[row] & MeshFlags.OutlineOnly) == 0)
                {
                    use[row] = (byte)(use[row] | RenderContext.InRays);
                }
            }
        }
    }

    /// <summary>
    /// Lists the parts of every row the camera, a shadow or rays see, in row order, at its level of detail: notes where it stood the
    /// frame before, poses the skinned parts of a row that names a pose (or gathers them into the frame's instanced skins), and places each part's box in the world.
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
        bool oddBalls = context.OddBalls;
        _history.Begin(count);
        int[] poses = meshes.Pose;
        sbyte[] levels = context.RowLevel;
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
            int level = levels[row];
            if (level < 0)
            {
                continue;
            }

            // A row whose place or ball holds a number that is not finite is drawn nowhere: not in the view, in no shadow and
            // in no ray structure, where it would be undefined.
            Matrix4x4 world = meshes.World[row];
            bool placed = Finite.Is(world);
            bool round = true;
            if (oddBalls)
            {
                Vector4 ball = new Vector4(meshes.BoundsX[row], meshes.BoundsY[row], meshes.BoundsZ[row], meshes.BoundsRadius[row]);
                round = Finite.Is(ball);
            }

            if (!placed || !round)
            {
                // A row with an odd ball was counted as the view was culled.
                use[row] = 0;
                if (round)
                {
                    context.Odd.Meshes++;
                }

                continue;
            }

            int id = meshes.Id[row];
            Matrix4x4 before;
            bool known = _history.TryGetBefore(row, id, out before);
            if (!known || resets)
            {
                before = world;
            }

            previousWorlds[row] = before;
            _history.Keep(row, id, world);
            bool inView = (use[row] & RenderContext.InView) != 0;
            ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
            ReadOnlySpan<Bounds> boxes = _meshes.GetPartBoxes(mesh);
            ReadOnlySpan<int> levelParts = _meshes.GetLevelParts(mesh, level);
            ref readonly MeshPlace place = ref _meshes.GetPlace(mesh);
            VertexPlace posedVertices = new VertexPlace();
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
                draws.Place(draw, place, part);
                draws.InView[draw] = inView;
                draws.Casts[draw] = (draws.MaterialFlags[draw] & MaterialFlags.Transparent) == 0 && (meshes.Flags[row] & MeshFlags.OutlineOnly) == 0;
                bool partPosed = posed && partSkinned;
                draws.Posed[draw] = partPosed;
                if (partPosed)
                {
                    draws.Vertices[draw] = posedVertices;
                    draws.Box[draw] = reach;
                }
                else
                {
                    draws.Box[draw] = boxes[partNumber].Transform(world);
                }
            }

            drawCount[row] = draws.Count - firstDraw[row];
        }
    }
}

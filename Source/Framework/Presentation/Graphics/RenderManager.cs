using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Animation;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Lights;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Touches;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Framework.Graphics;

/// <summary>
/// What the world looks like, and the step that shows it. Its tables say which mesh an entity is drawn with, which light it carries,
/// which volume it marks, which decal it shines, which coat of paint it wears, which batches of copies stand where and who wants what
/// outlined; each table's rows are rows of the Engine's render scene of their layer, kept in step, so a frame writes only what moved and
/// lends poses rather than copying them. It draws the views it has: the created ones first, each into its texture, then the main view
/// into the window, the overlays over it. Named apart from the Engine's GraphicsManager, which it feeds. Pattern: Facade.
/// </summary>
public sealed class RenderManager : IDisposable
{
    // In metres, from the middle: how far a person reaches, and the most of what carries them that is kept in sight.
    private const float HeroReach = 1;
    private const float CarrierReach = 5;

    public readonly MeshLookTable Meshes;
    public readonly LightTable Lights;
    public readonly FogTable Fog;
    public readonly IndoorTable Indoors;
    public readonly ProbeTable Probes;
    public readonly DecalTable Decals;
    public readonly CoatTable Coats;
    public readonly InstanceBatchTable Batches;

    /// <summary>Who parts the grass and rings the water.</summary>
    public readonly TouchTable Touches;
    public readonly OutlineRequests Outlines;

    /// <summary>The game's picture, drawn as the player's settings say (<c>r.</c>) from the moment one is changed.</summary>
    public readonly RenderView MainView;

    /// <summary>
    /// Whom the main view is about while it shows them, as the game's player, or what carries them, as a car: plants thin out before them,
    /// rain falls round them, and what is near them is drawn finest.
    /// </summary>
    public Entity Hero;

    /// <summary>What the last frame drew and what it cost.</summary>
    public GraphicsStatistics Statistics;

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly AnimationManager _animation;
    private readonly GraphicsManager _graphics;
    private readonly LightingManager _lighting;
    private readonly LayerScenes _scenes;
    private readonly List<RenderView> _views = new List<RenderView>();
    private readonly RenderScene _empty = new RenderScene();
    private readonly bool[] _drawn = new bool[RenderLayers.Count];
    private RenderView[] _viewArray = Array.Empty<RenderView>();
    private double _time;
    private int _stamp;
    private bool _disposed;

    /// <summary>The main view draws into the window when there is one and the description doesn't ask otherwise, else into a texture of its size.</summary>
    public RenderManager(EntityManager entities, TransformManager transforms, ComponentKinds kinds, VolumeShapes volumes, AnimationManager animation, LightingManager lighting, GraphicsManager graphics, ResourceManager resources, in RenderViewDescription main, LogCategory log)
    {
        _entities = entities;
        _transforms = transforms;
        _animation = animation;
        _graphics = graphics;
        _lighting = lighting;
        _scenes = lighting.Scenes;
        Outlines = new OutlineRequests();
        Coats = new CoatTable(transforms, entities, _scenes, resources, log);
        Meshes = new MeshLookTable(transforms, entities, _scenes, Outlines, Coats, resources, graphics.Materials.Default, log);
        Lights = lighting.Lights;
        Fog = lighting.Fog;
        Indoors = lighting.Indoors;
        Probes = new ProbeTable(transforms, entities, _scenes);
        Decals = new DecalTable(transforms, entities, _scenes, Meshes, graphics.Materials.Default);
        Batches = new InstanceBatchTable(transforms, entities, _scenes, graphics.Materials.Default);
        Touches = new TouchTable(transforms, entities);
        if (graphics.Swapchain is not null && !main.OffScreen)
        {
            Renderer renderer = graphics.CreateRenderer(graphics.Swapchain.Format);
            renderer.Sky = true;
            MainView = new RenderView(renderer, null, main.Layer);
        }
        else
        {
            MainView = MakeView(in main);
        }

        ApplySettings();
        graphics.Settings.Changed += ApplySettings;
        _scenes.Get(main.Layer);
        GraphicsScenes scenes = new GraphicsScenes(resources);
        kinds.Register(new MeshLookKind(this, scenes, animation.Animators));
        kinds.Register(new VolumeKind(Probes, volumes, resources, VolumeKind.Probes));
        kinds.Register(new InstanceBatchKind(this, scenes));
        kinds.Register(new TouchKind(Touches));
        kinds.Register(new DecalKind(Decals, scenes, volumes));
        kinds.Register(new CoatKind(Coats, scenes, resources));
    }

    /// <summary>
    /// Declares the kinds a Render Manager reads as left out, for a game with no graphics (a server, a test): its scenes keep
    /// their looks, probes, decals, coats and batches and write them back, with no warning. Its lights, indoor boxes and fog it keeps.
    /// </summary>
    public static void LeaveOutKinds(ComponentKinds kinds)
    {
        kinds.LeaveOut(MeshLookKind.Key);
        kinds.LeaveOut(VolumeKind.Keys[VolumeKind.Probes]);
        kinds.LeaveOut(InstanceBatchKind.Key);
        kinds.LeaveOut(TouchKind.Key);
        kinds.LeaveOut(DecalKind.Key);
        kinds.LeaveOut(CoatKind.Key);
    }

    /// <summary>The views made with <see cref="CreateView"/>, drawn in the order they were made, before the main view.</summary>
    public ReadOnlySpan<RenderView> Views
    {
        get
        {
            return _viewArray;
        }
    }

    /// <summary>The layer's render scene, as the tables keep it; made when first asked for.</summary>
    public RenderScene GetScene(int layer)
    {
        return _scenes.Get(layer);
    }

    /// <summary>Moves everything the entity is drawn with, its look, light, volumes, decal, coat and batch, to the layer.</summary>
    public void SetLayer(Entity entity, int layer)
    {
        if (Meshes.Has(entity))
        {
            Meshes.SetLayer(entity, layer);
        }

        _lighting.SetLayer(entity, layer);
        LightingManager.MoveRow(Probes, entity, layer);
        LightingManager.MoveRow(Decals, entity, layer);
        LightingManager.MoveRow(Coats, entity, layer);
        BatchHandle batch = Batches.Get(entity);
        if (!batch.IsNone)
        {
            Batches.SetLayer(batch, layer);
        }
    }

    /// <summary>A view of its own size and layer, drawing into a texture a UI or another pass may sample; destroy it when done.</summary>
    public RenderView CreateView(in RenderViewDescription description)
    {
        RenderView view = MakeView(in description);
        _scenes.Get(description.Layer);
        _views.Add(view);
        _viewArray = _views.ToArray();
        return view;
    }

    /// <summary>
    /// Draws the main view at a new size from the next frame, for a main view drawn off screen (an editor's viewport); one drawn into
    /// the window follows the window.
    /// </summary>
    public void ResizeMainView(int width, int height)
    {
        GpuTexture? target = MainView.Target;
        if (target is null)
        {
            throw new InvalidOperationException("The main view draws into the window and follows its size.");
        }

        if (width <= 0 || height <= 0)
        {
            throw new ArgumentException("A view is at least one pixel wide and high.");
        }

        if (target.Description.Width == width && target.Description.Height == height)
        {
            return;
        }

        _graphics.Device.WaitIdle();
        GpuTexture made = MakeTarget(width, height, target.Description.Format);
        MainView.Retarget(made);
    }

    /// <summary>Takes the view down once the GPU is done with it; the main view stays.</summary>
    public void DestroyView(RenderView view)
    {
        if (!_views.Remove(view))
        {
            throw new ArgumentException("The view was not made here, or was destroyed already.", nameof(view));
        }

        _viewArray = _views.ToArray();
        _graphics.Device.WaitIdle();
        view.Dispose();
    }

    /// <summary>A pass drawn over the main view after its own, such as the UI or a debug page, in the order added; the view disposes it.</summary>
    public void AddOverlay(IRenderPass pass)
    {
        MainView.Renderer.AddPass(pass);
    }

    /// <summary>Takes a pass off the main view without disposing it.</summary>
    public bool RemoveOverlay(IRenderPass pass)
    {
        return MainView.Renderer.RemovePass(pass);
    }

    /// <summary>
    /// Writes the frame into the tables' scenes: what turned active or inactive, the rows whose entity moved since the last frame
    /// (published or not yet), the coats looks wear, the outlines asked for, the cutaway, the materials no row names given back, then the poses.
    /// </summary>
    public void Update()
    {
        long start = TimeManager.GetTimestamp();
        _stamp++;
        ReadOnlySpan<Entity> changed = _entities.ActiveChanged;
        for (int i = 0; i < changed.Length; i++)
        {
            Entity entity = changed[i];
            if (!_entities.IsAlive(entity))
            {
                continue;
            }

            bool active = _entities.IsActive(entity);
            Meshes.SetActive(entity, active);
            _lighting.SetActive(entity, active);
            Probes.SetActive(entity, active);
            Decals.SetActive(entity, active);
            Coats.SetActive(entity, active);
            Batches.SetActive(entity, active);
        }

        int moved = WriteMoved(_transforms.Moved);
        moved += WriteMoved(_transforms.Moving);
        Meshes.WriteCoats();
        Meshes.WriteOutlines();
        Indoors.WriteCutaway();
        Meshes.TrimMaterials();
        Batches.TrimMaterials();
        Statistics.PosesChanged = Meshes.WritePoses(_animation.Animators, _stamp);
        Statistics.Poses = CountPoses();
        Statistics.MovedRows = moved;
        Statistics.Looks = Meshes.Count;
        Statistics.Lights = Lights.Count;
        Statistics.Volumes = Fog.Count + Indoors.Count + Probes.Count;
        Statistics.Batches = Batches.Count;
        Statistics.Decals = Decals.Count;
        Statistics.Coats = Coats.Count;
        Statistics.WriteMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
    }

    /// <summary>
    /// Writes the frame (<see cref="Update"/>), then draws every enabled view, the created ones first and the main view last, and
    /// tells each animated look's animator whether a view saw it. The seconds given move the weather on: wind, rain and drifting fog. Nothing is drawn while the window is minimized. A view that throws
    /// ends the frame with what was drawn, so the next frame draws again.
    /// </summary>
    public void Render(float seconds)
    {
        Update();
        TouchPoints touches = _scenes.Get(RenderLayers.World).Touches;
        Touches.Write(touches, seconds);
        _time += seconds;
        long start = TimeManager.GetTimestamp();
        Array.Clear(_drawn);
        Statistics.Views = 0;
        GpuTexture? back;
        CommandList? commands = _graphics.BeginFrame(out back);
        if (commands is null)
        {
            _scenes.ClearTouches();
            Meshes.TellSeen(_animation.Animators, _drawn);
            Statistics.DrawMilliseconds = 0;
            return;
        }

        try
        {
            DrawViews(commands, back);
        }
        catch
        {
            _graphics.EndFailedFrame();
            throw;
        }
        finally
        {
            _scenes.ClearTouches();
        }

        _graphics.EndFrame();
        Meshes.TellSeen(_animation.Animators, _drawn);
        Statistics.DrawMilliseconds = TimeManager.GetMilliseconds(start, TimeManager.GetTimestamp());
    }

    /// <summary>At the frame's end, every table forgets the destroyed entities.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Meshes.RemoveDestroyed(destroyed);
        Probes.RemoveDestroyed(destroyed);
        Decals.RemoveDestroyed(destroyed);
        Coats.RemoveDestroyed(destroyed);
        Batches.RemoveDestroyed(destroyed);
        Touches.RemoveDestroyed(destroyed);
        Outlines.RemoveDestroyed(destroyed);
    }

    /// <summary>Waits for the GPU, then takes the views down; the Graphics Manager outlives it.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _graphics.Settings.Changed -= ApplySettings;
        _graphics.Device.WaitIdle();
        for (int i = 0; i < _views.Count; i++)
        {
            _views[i].Dispose();
        }

        _views.Clear();
        MainView.Dispose();
        Coats.Dispose();
    }

    private void ApplySettings()
    {
        _graphics.Settings.Apply(MainView.Renderer);
    }

    private void DrawViews(CommandList commands, GpuTexture? back)
    {
        for (int i = 0; i < _viewArray.Length; i++)
        {
            RenderView view = _viewArray[i];
            if (view.Enabled)
            {
                Draw(commands, view, view.Target!);
            }
        }

        GpuTexture? target = MainView.Target;
        if (target is null)
        {
            target = back;
        }

        if (target is null)
        {
            return;
        }

        if (MainView.Enabled)
        {
            FindHero(target);
            Draw(commands, MainView, target);
        }
        else
        {
            MainView.Renderer.Render(commands, _empty, target);
        }
    }

    // The hero while the picture shows them, or what carries them, as a car does.
    private void FindHero(GpuTexture target)
    {
        Renderer renderer = MainView.Renderer;
        renderer.Focus = null;
        if (!_entities.IsActive(Hero) || !MainView.Camera.IsWhole)
        {
            return;
        }

        Matrix4x4 place = _transforms.GetWorld(Hero);
        Vector3 middle = place.Translation + Vector3.UnitY;
        float reach = HeroReach;
        Entity carrier = _transforms.GetParent(Hero);
        if (!carrier.IsNone)
        {
            TakeLarger(carrier, ref middle, ref reach);
            for (Entity part = _transforms.GetFirstChild(carrier); !part.IsNone; part = _transforms.GetNextSibling(part))
            {
                TakeLarger(part, ref middle, ref reach);
            }

            reach = MathF.Min(reach, CarrierReach);
        }

        CameraView view = CameraView.Create(in MainView.Camera, target.Description.Width, target.Description.Height);
        Frustum picture = new Frustum(in view.ViewProjection);
        if (picture.Intersects(middle, reach))
        {
            renderer.Focus = middle;
            renderer.FocusReach = reach;
        }
    }

    private void TakeLarger(Entity part, ref Vector3 middle, ref float reach)
    {
        if (Meshes.GetRow(part) < 0)
        {
            return;
        }

        BoundingSphere bounds = Meshes.GetBounds(part);
        if (bounds.Radius > reach)
        {
            middle = bounds.Center;
            reach = bounds.Radius;
        }
    }

    private RenderView MakeView(in RenderViewDescription description)
    {
        LayerScenes.Check(description.Layer);
        if (description.Width <= 0 || description.Height <= 0)
        {
            throw new ArgumentException("A view is at least one pixel wide and high.", nameof(description));
        }

        PixelFormat format = PixelFormat.Rgba8UNorm;
        if (description.Srgb)
        {
            format = PixelFormat.Rgba8UNormSrgb;
        }

        GpuTexture target = MakeTarget(description.Width, description.Height, format);
        Renderer renderer = _graphics.CreateRenderer(format);
        return new RenderView(renderer, target, description.Layer);
    }

    private GpuTexture MakeTarget(int width, int height, PixelFormat format)
    {
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription texture = new TextureDescription(width, height, format, usage);
        texture.Name = "View";
        return _graphics.Device.CreateTexture(texture);
    }

    private void Draw(CommandList commands, RenderView view, GpuTexture target)
    {
        RenderScene scene = _scenes.Get(view.Layer);
        if (view.Cut)
        {
            view.Cut = false;
            view.Cuts++;
        }

        scene.Cuts = view.Cuts;
        scene.Time = _time;
        view.Renderer.Render(commands, scene, target, in view.Camera);
        _drawn[view.Layer] = true;
        Statistics.Views++;
    }

    private int WriteMoved(ReadOnlySpan<Entity> moved)
    {
        if (moved.Length == 0)
        {
            return 0;
        }

        int written = Meshes.WriteMoved(moved, _stamp);
        written += _lighting.WriteMoved(moved);
        written += Probes.WriteMoved(moved);
        written += Decals.WriteMoved(moved);
        written += Coats.WriteMoved(moved);
        written += Batches.WriteMoved(moved);
        return written;
    }

    private int CountPoses()
    {
        int poses = 0;
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            RenderScene? scene = _scenes.Find(layer);
            if (scene is not null)
            {
                poses += scene.Skins.Count;
            }
        }

        return poses;
    }
}

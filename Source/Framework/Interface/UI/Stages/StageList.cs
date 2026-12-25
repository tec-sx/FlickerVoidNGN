using System;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Animation;
using Straylight.Framework.Direction;
using Straylight.Framework.Direction.Moods;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Lights;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Scenes;
using Straylight.Framework.UI.Controls;

namespace Straylight.Framework.UI.Stages;

/// <summary>
/// The interface's stages (<see cref="Stage"/>): made from scene files on layers of their own, shown by the stage views that hold
/// them, each drawn by a view of its own at its stage view's size and laid over the interface at its place. Once a frame after the
/// layout it sees where each stage view stands: a stage newly shown wakes its entities and draws from the next frame, when its actors
/// were posed once; a stage hidden holds them still and draws nothing; a shown one turns its turntables by the real seconds.
/// </summary>
public sealed class StageList
{
    /// <summary>Frames a stage view keeps its new size before the stage's picture is made at it; until then the old one is stretched.</summary>
    internal const int SettleFrames = 4;

    /// <summary>The turntables of every scene, which only a stage turns.</summary>
    public readonly ComponentTable<Turntable> Turntables = new ComponentTable<Turntable>();

    private readonly EntityManager _entities;
    private readonly SceneManager _scenes;
    private readonly TransformManager _transforms;
    private readonly AnimationManager _animation;
    private readonly LightingManager _lighting;
    private readonly RenderManager? _render;
    private readonly DirectionManager? _direction;
    private readonly LogCategory _log;
    private Stage[] _stages = new Stage[2];
    private int _count;
    private int _shown;

    internal StageList(
        EntityManager entities,
        SceneManager scenes,
        ComponentKinds kinds,
        TransformManager transforms,
        AnimationManager animation,
        LightingManager lighting,
        RenderManager? render,
        DirectionManager? direction,
        LogCategory log)
    {
        _entities = entities;
        _scenes = scenes;
        _transforms = transforms;
        _animation = animation;
        _lighting = lighting;
        _render = render;
        _direction = direction;
        _log = log;
        kinds.Register(new TurntableKind(Turntables));
    }

    public int Count
    {
        get
        {
            return _count;
        }
    }

    public Stage this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _stages[index];
        }
    }

    /// <summary>The stages shown at the last layout.</summary>
    public int Shown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>
    /// A stage of the scene file, loaded apart from the game's, its looks, batches, lights and volumes moved to the description's layer and
    /// its actors set to play by real seconds; held still until a stage view shows it. With drawing, its scene needs a camera. A layer
    /// out of range throws <see cref="ArgumentOutOfRangeException"/>, the world's or another stage's <see cref="ArgumentException"/>.
    /// </summary>
    public Stage Create(string path, in StageDescription description)
    {
        int layer = description.Layer;
        if ((uint)layer >= RenderLayers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(description), "A stage's layer is a number from 1 to " + (RenderLayers.Count - 1) + ".");
        }

        if (layer == RenderLayers.World)
        {
            throw new ArgumentException("A stage stands on a layer of its own, never the world's.", nameof(description));
        }

        for (int i = 0; i < _count; i++)
        {
            if (_stages[i].Layer == layer)
            {
                throw new ArgumentException("Layer " + layer + " holds the stage of " + _stages[i].Scene.Path + " already.", nameof(description));
            }
        }

        Scene scene = _scenes.LoadApart(path);
        Entity camera = FindCamera(scene);
        if (_render is not null && camera.IsNone)
        {
            _scenes.Unload(scene);
            throw new InvalidOperationException(path + " has no camera to be seen through, so it can't be a stage.");
        }

        ReadOnlySpan<Entity> entities = scene.Entities;
        int turntableCount = 0;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (_render is not null)
            {
                _render.SetLayer(entity, layer);
            }
            else
            {
                _lighting.SetLayer(entity, layer);
            }

            if (_animation.Animators.Has(entity))
            {
                _animation.Animators.SetRealTime(entity, true);
            }

            if (Turntables.Has(entity))
            {
                turntableCount++;
            }

            _entities.SetActive(entity, false);
        }

        Entity[] turntables = new Entity[turntableCount];
        int at = 0;
        for (int i = 0; i < entities.Length; i++)
        {
            if (Turntables.Has(entities[i]))
            {
                turntables[at] = entities[i];
                at++;
            }
        }

        MoodDirector? mood = MakeMood(description.Mood, camera);
        Stage stage = new Stage(this, scene, layer, camera, mood, turntables);
        if (_count == _stages.Length)
        {
            Array.Resize(ref _stages, _count * 2);
        }

        _stages[_count] = stage;
        _count++;
        return stage;
    }

    /// <summary>Takes the stage down: its view once the GPU is done with it, then its scene. One destroyed already throws.</summary>
    public void Destroy(Stage stage)
    {
        int found = Array.IndexOf(_stages, stage, 0, _count);
        if (found < 0)
        {
            throw new ArgumentException("The stage was not made here, or was destroyed already.", nameof(stage));
        }

        for (int i = found; i < _count - 1; i++)
        {
            _stages[i] = _stages[i + 1];
        }

        _count--;
        _stages[_count] = null!;
        DestroyView(stage);
        stage.Destroyed = true;
        stage.SetShown(false);
        stage.Viewer = null;
        _scenes.Unload(stage.Scene);
    }

    /// <summary>After the layout, by real seconds: each stage shown or hidden by where its stage view stands, and the shown ones turned and directed.</summary>
    internal void Update(float seconds)
    {
        _shown = 0;
        for (int i = 0; i < _count; i++)
        {
            Stage stage = _stages[i];
            bool seen = Measure(stage);
            if (!seen)
            {
                if (stage.IsShown)
                {
                    Hide(stage);
                }

                continue;
            }

            _shown++;
            if (!stage.IsShown)
            {
                Wake(stage);
                stage.SetShown(true);
                stage.Ready = false;
            }
            else
            {
                stage.Ready = true;
            }

            stage.Spin(seconds);
            if (stage.Mood is not null)
            {
                stage.Mood.Update(seconds);
            }

            Direct(stage);
        }
    }

    /// <summary>Lays the picture of every stage drawn this frame over the target at its place.</summary>
    internal void Draw(CommandList commands, GpuTexture target, TextureOverlay overlay)
    {
        for (int i = 0; i < _count; i++)
        {
            Stage stage = _stages[i];
            RenderView? view = stage.DrawnBy;
            if (view is not null && view.Enabled)
            {
                overlay.Draw(commands, target, view.Target!, stage.X, stage.Y, stage.Width, stage.Height);
            }
        }
    }

    /// <summary>Takes the views down; the scenes go with the game.</summary>
    internal void Dispose()
    {
        for (int i = 0; i < _count; i++)
        {
            DestroyView(_stages[i]);
        }
    }

    internal void Rotate(Entity entity, float degrees)
    {
        if (!_transforms.Has(entity))
        {
            return;
        }

        Transform local = _transforms.GetLocal(entity);
        local.Rotation = Stage.TurnAboutUp(local.Rotation, degrees);
        _transforms.SetLocal(entity, in local);
    }

    /// <summary>Whether the stage's view is on screen with an area, which it is given in pixels.</summary>
    private static bool Measure(Stage stage)
    {
        StageView? viewer = stage.Viewer;
        if (viewer is null || viewer.View is null || !viewer.IsVisible)
        {
            return false;
        }

        Noesis.Point corner = viewer.PointToScreen(new Noesis.Point(0, 0));
        Noesis.Point far = viewer.PointToScreen(new Noesis.Point(viewer.ActualWidth, viewer.ActualHeight));
        int x = (int)MathF.Round(corner.X);
        int y = (int)MathF.Round(corner.Y);
        int width = (int)MathF.Round(far.X) - x;
        int height = (int)MathF.Round(far.Y) - y;
        if (width <= 0 || height <= 0)
        {
            return false;
        }

        stage.Place(x, y, width, height);
        return true;
    }

    /// <summary>Its entities wake, but for those the game held still.</summary>
    private void Wake(Stage stage)
    {
        ReadOnlySpan<Entity> entities = stage.Scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!stage.HeldStill.Contains(entity))
            {
                _entities.SetActive(entity, true);
            }
        }

        stage.HeldStill.Clear();
    }

    /// <summary>Its entities are held still, those the game held still remembered, and its view draws no more.</summary>
    private void Hide(Stage stage)
    {
        stage.SetShown(false);
        stage.Ready = false;
        stage.HeldStill.Clear();
        ReadOnlySpan<Entity> entities = stage.Scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_entities.IsActive(entity))
            {
                stage.HeldStill.Add(entity);
            }

            _entities.SetActive(entity, false);
        }

        if (stage.DrawnBy is not null)
        {
            stage.DrawnBy.Enabled = false;
        }
    }

    /// <summary>Gives the stage's view its camera's pose of this frame, made again first once its stage view stood at another size for some frames, and the main view's settings.</summary>
    private void Direct(Stage stage)
    {
        if (_render is null)
        {
            return;
        }

        RenderView? view = stage.DrawnBy;
        bool fits = view is not null && view.Target!.Description.Width == stage.Width && view.Target.Description.Height == stage.Height;
        if (view is null || (!fits && stage.StillFrames >= SettleFrames))
        {
            DestroyView(stage);
            view = MakeView(stage);
        }

        Renderer main = _render.MainView.Renderer;
        view.Renderer.RayTracing = main.RayTracing;
        view.Renderer.RayReconstruction = main.RayReconstruction;
        view.Renderer.Probes = main.Probes;
        view.Renderer.LiveProbes = main.LiveProbes;
        view.Renderer.LocalLights = main.LocalLights;
        view.Renderer.FlatLook = main.FlatLook;

        view.Enabled = stage.Ready;
        if (_direction is not null && _direction.Cameras.Has(stage.Camera))
        {
            view.Camera = _direction.Cameras.GetSetup(stage.Camera);
        }
    }

    private RenderView MakeView(Stage stage)
    {
        RenderViewDescription description = new RenderViewDescription(stage.Width, stage.Height, stage.Layer);
        RenderView view = _render!.CreateView(in description);
        view.Cut = true;
        if (stage.Mood is not null)
        {
            view.Mood = stage.Mood.Current;
        }

        stage.DrawnBy = view;
        return view;
    }

    private void DestroyView(Stage stage)
    {
        if (stage.DrawnBy is null)
        {
            return;
        }

        _render!.DestroyView(stage.DrawnBy);
        stage.DrawnBy = null;
    }

    private Entity FindCamera(Scene scene)
    {
        if (_direction is null)
        {
            return Entity.None;
        }

        ReadOnlySpan<Entity> entities = scene.Entities;
        for (int i = 0; i < entities.Length; i++)
        {
            if (_direction.Cameras.Has(entities[i]))
            {
                return entities[i];
            }
        }

        return Entity.None;
    }

    private MoodDirector? MakeMood(string path, Entity camera)
    {
        if (_direction is null)
        {
            return null;
        }

        MoodDirector mood = new MoodDirector();
        if (path.Length > 0)
        {
            MoodFile? file = _direction.Library.FindMood(path);
            if (file is null)
            {
                _log.Write(LogLevel.Warning, "The stage's mood " + path + " can't be read, so it is lit by the defaults.");
            }
            else
            {
                mood.AddLayer(file, 1, MoodDirector.ScenePriority, 0);
            }
        }

        if (!camera.IsNone)
        {
            string lensPath = _direction.Cameras.GetLens(camera);
            if (lensPath.Length > 0)
            {
                Lens? lens = _direction.Library.FindLens(lensPath);
                mood.SetLens(lens, 0);
            }
        }

        mood.Update(0);
        return mood;
    }
}

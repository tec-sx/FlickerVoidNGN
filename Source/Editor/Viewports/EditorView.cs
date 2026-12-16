using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.SLMath;
using Straylight.Editor.Scenes;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Scenes;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The game made by its setup with no window and no sound, which draws the open scene from the editor's camera into a picture of its
/// own and copies it to the CPU for the viewport. The open scene is read from the editor's copy, so an edit shows before it is saved.
/// Once played it runs by the real clock and shows its own main picture, through its own cameras with its interface over, the
/// viewport's mouse and keys given to it; a game is played once, and stopping it is making the view anew.
/// </summary>
public sealed class EditorView : IDisposable
{
    /// <summary>The main view is left unseen: the editor draws through a view of its own, which it can make anew at any size.</summary>
    private const int UnseenSize = 8;

    /// <summary>How near, in pixels, a click must fall to an entity's place to choose an entity with no body.</summary>
    public const float PickRadius = 24;

    public readonly Game Game;

    private readonly GameSetup _setup;
    private readonly MemoryFileSource _edits;
    private readonly HashSet<string> _edited = new HashSet<string>(StringComparer.Ordinal);
    private readonly TimeSpan _step = TimeSpan.FromSeconds(1.0 / 60);
    private RenderView _view;
    private GpuBuffer _readback;
    private int _pitch;
    private int _width;
    private int _height;
    private Scene? _scene;
    private SceneDocument? _document;
    private int _shownVersion = -1;
    private string _problem = string.Empty;
    private bool _cut = true;
    private bool _playing;
    private long _lastFrame;

    /// <summary>A frame longer than this, such as a pause in the debugger, counts as this long while playing.</summary>
    private static readonly TimeSpan LongestFrame = TimeSpan.FromMilliseconds(100);

    public EditorView(GameSetup setup, string builtContent, int width, int height, ILogOutput[] log)
    {
        _setup = setup;
        GameOptions options = new GameOptions();
        setup.Configure(options, builtContent);
        options.Engine.ManualTime = true;
        options.Engine.Log.Outputs = log;
        options.Engine.Graphics = new GraphicsOptions();
        options.Engine.Sound = null;
        options.Engine.Input = true;
        options.UserBindingsFile = null;
        options.StartScene = null;
        options.StartPlaying = false;
        options.MainView = new RenderViewDescription(UnseenSize, UnseenSize, RenderLayers.World);
        _edits = new MemoryFileSource("editor", false);
        IFileSource[] sources = options.Engine.Resources.Sources;
        IFileSource[] withEdits = new IFileSource[sources.Length + 1];
        Array.Copy(sources, withEdits, sources.Length);
        withEdits[sources.Length] = _edits;
        options.Engine.Resources.Sources = withEdits;
        Game = Game.Create(options);
        RenderManager graphics = Graphics;
        graphics.MainView.Enabled = false;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _view = MakeView(graphics, _width, _height);
        _readback = MakeReadback(out _pitch);
    }

    public int Width
    {
        get { return _width; }
    }

    public int Height
    {
        get { return _height; }
    }

    public bool IsPlaying
    {
        get { return _playing; }
    }

    /// <summary>What went wrong showing the scene last, empty when it showed.</summary>
    public string Problem
    {
        get { return _problem; }
    }

    private RenderManager Graphics
    {
        get
        {
            RenderManager? graphics = Game.Graphics;
            if (graphics is null)
            {
                throw new InvalidOperationException("The game was made without graphics.");
            }

            return graphics;
        }
    }

    /// <summary>Shows the scene; it is loaded again whenever it has changed since.</summary>
    public void Show(SceneDocument document)
    {
        if (_playing)
        {
            return;
        }

        if (ReferenceEquals(document, _document) && document.Version == _shownVersion)
        {
            return;
        }

        _document = document;
        _shownVersion = document.Version;
        string text = document.ToText();
        if (_edited.Add(document.Path))
        {
            _edits.Add(document.Path, text);
        }
        else
        {
            _edits.Change(document.Path, text);
        }

        Game.Engine.Resources.DeliverChanges();
        _cut = true;
        if (_scene is not null)
        {
            Game.Scenes.Unload(_scene);
            _scene = null;
        }

        Scene? scene;
        string problem;
        if (Game.Scenes.TryLoad(document.Path, out scene, out problem))
        {
            _scene = scene;
            _problem = string.Empty;
        }
        else
        {
            _problem = problem;
        }
    }

    /// <summary>Makes the picture anew at the size, for a viewport that was resized.</summary>
    public void Resize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (width == _width && height == _height)
        {
            return;
        }

        RenderManager graphics = Graphics;
        GraphicsDevice device = graphics.MainView.Renderer.Device;
        device.WaitIdle();
        graphics.DestroyView(_view);
        _readback.Dispose();
        _width = width;
        _height = height;
        _view = MakeView(graphics, width, height);
        _view.Enabled = !_playing;
        if (_playing)
        {
            graphics.ResizeMainView(width, height);
            SetScreen();
        }

        _readback = MakeReadback(out _pitch);
        _cut = true;
    }

    /// <summary>Plays the game from the scene as shown: the world runs, through the game's cameras, until the view is made anew.</summary>
    public void Play()
    {
        if (_playing)
        {
            return;
        }

        _playing = true;
        RenderManager graphics = Graphics;
        graphics.ResizeMainView(_width, _height);
        graphics.MainView.Enabled = true;
        _view.Enabled = false;
        SetScreen();
        Game.Play();
        _lastFrame = Stopwatch.GetTimestamp();
    }

    /// <summary>Gives the playing game a mouse or key event; nothing while editing.</summary>
    public void Feed(InputEvent input)
    {
        InputManager? hands = Game.Engine.Input;
        if (!_playing || hands is null)
        {
            return;
        }

        hands.Events.Add(input);
    }

    private void SetScreen()
    {
        if (Game.Input is not null)
        {
            Game.Input.Pointer.SetScreen(_width, _height);
        }
    }

    /// <summary>
    /// Runs a frame and copies the picture into the pixels, 4 bytes each, red first, row by row: while editing the world still, from
    /// the camera; while playing by the real clock, the game's own. False, with nothing copied, once the game asked to end.
    /// </summary>
    public bool Render(OrbitCamera camera, Span<byte> pixels)
    {
        int rowBytes = _width * 4;
        if (pixels.Length < rowBytes * _height)
        {
            throw new ArgumentException("The pixels hold less than the picture.", nameof(pixels));
        }

        GpuTexture target;
        if (_playing)
        {
            long now = Stopwatch.GetTimestamp();
            TimeSpan elapsed = Stopwatch.GetElapsedTime(_lastFrame, now);
            _lastFrame = now;
            if (elapsed > LongestFrame)
            {
                elapsed = LongestFrame;
            }

            Game.Engine.Time.Advance(elapsed);
            if (!Game.RunFrame())
            {
                return false;
            }

            target = Graphics.MainView.Target!;
        }
        else
        {
            _view.Camera = camera.ToSetup();
            _view.Cut = _cut;
            _cut = false;
            DirectionManager? direction = Game.Direction;
            if (direction is not null)
            {
                _view.Mood = direction.Mood.Current;
            }

            Game.Engine.Time.Advance(_step);
            Game.RunFrame();
            target = _view.Target!;
        }

        GraphicsDevice device = _view.Renderer.Device;
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(target, ResourceState.CopySource);
        commands.CopyTextureToBuffer(target, _readback, 0, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        for (int y = 0; y < _height; y++)
        {
            Span<byte> row = pixels.Slice(y * rowBytes, rowBytes);
            long offset = (long)y * _pitch;
            _readback.Read(row, offset);
        }

        return true;
    }

    /// <summary>
    /// The id of what is under a pixel of the picture: the body the ray from the camera hits first, else the entity whose place is
    /// seen nearest the pixel within <see cref="PickRadius"/>, such as a light or a camera; empty for nothing.
    /// </summary>
    public string Pick(OrbitCamera camera, Vector2 pixel)
    {
        if (_document is null)
        {
            return string.Empty;
        }

        Ray ray = camera.GetRay(pixel, _width, _height);
        RayHit hit;
        if (Game.Physics.Raycast(in ray, camera.FarPlane, LayerMask.All, out hit))
        {
            EntityId hitId = Game.Names.GetId(hit.Entity);
            if (!hitId.IsNone)
            {
                return hitId.ToString();
            }
        }

        string nearest = string.Empty;
        float best = PickRadius * PickRadius;
        IReadOnlyList<SceneEntity> entities = _document.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            string id = entities[index].Id;
            EntityId parsed;
            if (!EntityId.TryParse(id, out parsed))
            {
                continue;
            }

            Entity entity = Game.Names.Find(parsed);
            if (entity.IsNone || !Game.Transforms.Has(entity))
            {
                continue;
            }

            Vector3 position = Game.Transforms.GetWorldPosition(entity);
            Vector2 seen;
            if (!camera.TryGetPixel(position, _width, _height, out seen))
            {
                continue;
            }

            float distance = Vector2.DistanceSquared(seen, pixel);
            if (distance < best)
            {
                best = distance;
                nearest = id;
            }
        }

        return nearest;
    }

    /// <summary>Where the entity of the id stands in the world and how it is turned, as the game has it; false for none.</summary>
    public bool TryGetWorld(string id, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.Zero;
        rotation = Quaternion.Identity;
        Entity entity = FindPlaced(id);
        if (entity.IsNone)
        {
            return false;
        }

        position = Game.Transforms.GetWorldPosition(entity);
        rotation = Game.Transforms.GetWorldRotation(entity);
        return true;
    }

    /// <summary>The world matrix of what the entity hangs under, the identity for a root.</summary>
    public Matrix4x4 GetParentWorld(string id)
    {
        Entity entity = FindPlaced(id);
        if (entity.IsNone)
        {
            return Matrix4x4.Identity;
        }

        Entity parent = Game.Transforms.GetParent(entity);
        if (parent.IsNone || !Game.Transforms.Has(parent))
        {
            return Matrix4x4.Identity;
        }

        return Game.Transforms.GetWorld(parent);
    }

    /// <summary>
    /// Moves the entity in the game to its place in the document at once, without loading the scene again, for a drag; the scene is
    /// loaded again at the document's next change.
    /// </summary>
    public void ShowLive(SceneDocument document, SceneEntity sceneEntity)
    {
        Entity entity = FindPlaced(sceneEntity.Id);
        if (entity.IsNone || !ReferenceEquals(document, _document))
        {
            return;
        }

        Transform local = Transform.Identity;
        local.Position = SceneEntity.ReadPosition(sceneEntity.Entry);
        local.Rotation = SceneEntity.ReadRotation(sceneEntity.Entry);
        local.Scale = SceneEntity.ReadScale(sceneEntity.Entry);
        Game.Transforms.SetLocal(entity, in local);
        _shownVersion = document.Version;
    }

    private Entity FindPlaced(string id)
    {
        EntityId parsed;
        if (!EntityId.TryParse(id, out parsed))
        {
            return Entity.None;
        }

        Entity entity = Game.Names.Find(parsed);
        if (entity.IsNone || !Game.Transforms.Has(entity))
        {
            return Entity.None;
        }

        return entity;
    }

    public void Dispose()
    {
        RenderView view = _view;
        view.Renderer.Device.WaitIdle();
        _readback.Dispose();
        Game.Dispose();
        _setup.Dispose();
    }

    private static RenderView MakeView(RenderManager graphics, int width, int height)
    {
        RenderViewDescription description = new RenderViewDescription(width, height, RenderLayers.World);
        description.OffScreen = true;
        RenderView view = graphics.CreateView(in description);
        Renderer main = graphics.MainView.Renderer;
        view.Renderer.RayTracing = main.RayTracing;
        view.Renderer.RayReconstruction = main.RayReconstruction;
        view.Renderer.Upscaling = main.Upscaling;
        view.Renderer.Probes = main.Probes;
        view.Renderer.LiveProbes = main.LiveProbes;
        view.Renderer.LocalLights = main.LocalLights;
        view.Renderer.GpuLightClusters = main.GpuLightClusters;
        view.Renderer.DepthFades = main.DepthFades;
        view.Renderer.Sky = true;
        return view;
    }

    private GpuBuffer MakeReadback(out int pitch)
    {
        GpuTexture target = _view.Target!;
        TextureDescription texture = target.Description;
        pitch = texture.Format.GetCopyRowPitch(texture.Width);
        BufferDescription description = new BufferDescription((long)pitch * texture.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        GraphicsDevice device = _view.Renderer.Device;
        return device.CreateBuffer(in description);
    }
}

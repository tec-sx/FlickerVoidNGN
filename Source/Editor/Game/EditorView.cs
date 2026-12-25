using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Views;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Direction;
using Straylight.Framework.Graphics;
using Straylight.Framework.Scenes;
using Straylight.Framework.UI;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using EditorCamera = Straylight.Editor.Core.Cameras.EditorCamera;

namespace Straylight.Editor.Game;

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

    /// <summary>How many bodies along a ray Greybox looks through for a shape.</summary>
    private const int ShapeHits = 16;

    public readonly Straylight.Framework.Game Game;

    private readonly GameSetup _setup;
    private readonly MemoryFileSource _edits;
    private readonly HashSet<string> _edited = new HashSet<string>(StringComparer.Ordinal);
    private readonly TimeSpan _step = TimeSpan.FromSeconds(1.0 / 60);
    private RenderView _view;
    private OverlayPass _overlay = null!;
    private GridPass _grid = null!;
    private GpuBuffer _readback;
    private SharedTexture? _shared;
    private CommandListRing? _sharedCommands;
    private int _pitch;
    private int _width;
    private int _height;
    private readonly bool[] _switches = new bool[(int)ViewSwitchType.Count];
    private Scene? _scene;
    private string _scenePath = string.Empty;
    private string _problem = string.Empty;
    private bool _cut = true;
    private bool _playing;
    private bool _running;
    private long _lastFrame;
    private string _previewId = string.Empty;
    private RenderView? _preview;
    private GpuBuffer? _previewReadback;
    private int _previewPitch;
    private bool _previewDrawn;
    private LightingMood? _drawnMood;
    private bool _flat;
    private string? _keptInColour;
    private string? _seeThrough;
    private string? _shownAgain;
    private string? _moodPath;
    private string? _playMood;

    /// <summary>The camera preview's width as a share of the picture's, its least width and its distance from the corner, as the old editor's.</summary>
    private const int PreviewShare = 4;
    private const int PreviewMinimumWidth = 64;
    private const int PreviewMargin = 12;

    /// <summary>How many frames' copies into the shared texture may be on the GPU at once.</summary>
    private const int SharedFramesInFlight = 3;

    /// <summary>A frame longer than the physics steps in one, such as after a pause in the debugger, counts as that long while playing, so no body falls behind the clock.</summary>
    private static readonly TimeSpan LongestFrame = TimeSpan.FromSeconds(PhysicsManager.MaxStepsPerFrame * PhysicsManager.StepSeconds);

    public EditorView(GameSetup setup, string builtContent, int width, int height, ILogOutput[] log)
    {
        _setup = setup;
        GameOptions options = new GameOptions();
        setup.Configure(options, builtContent);
        options.Engine.ManualTime = true;

        // Every job on the frame's own thread: the Engine's workers each check in before a job returns, and Avalonia's threads share
        // the cores here, so a late worker stalled the editor's frames (15-20 fps against 30 on the owner's PC, 2026-12-17).
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = log;
        options.Engine.Graphics = new GraphicsOptions();
        options.Engine.Sound = null;
        options.Engine.Input = true;
        options.UserBindingsFile = null;
        options.StartScene = null;
        options.StartPlaying = false;
        options.MainView = new RenderViewDescription(UnseenSize, UnseenSize, RenderLayers.World);
        options.MainView.Srgb = true;
        _edits = new MemoryFileSource("editor", false);
        IFileSource[] sources = options.Engine.Resources.Sources;
        IFileSource[] withEdits = new IFileSource[sources.Length + 2];
        string editorContent = System.IO.Path.Combine(AppContext.BaseDirectory, "Content");
        withEdits[0] = new FolderSource(editorContent);
        Array.Copy(sources, 0, withEdits, 1, sources.Length);
        withEdits[sources.Length + 1] = _edits;
        options.Engine.Resources.Sources = withEdits;
        Game = Straylight.Framework.Game.Create(options);
        RenderManager graphics = Graphics;
        graphics.MainView.Enabled = false;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        ReadSwitches();
        _view = MakeView(graphics, _width, _height);
        _readback = MakeReadback(out _pitch);
        GraphicsManager? engineGraphics = Game.Engine.Graphics;
        if (engineGraphics is not null)
        {
            engineGraphics.Settings.Changed += HandleSettingsChanged;
        }
    }

    /// <summary>What the next edit frame draws over the picture: icons, the selection and the gizmo.</summary>
    public OverlayBuilder Overlay
    {
        get { return _overlay.Overlay; }
    }

    /// <summary>The ground grid of the edit picture.</summary>
    public GridPass Grid
    {
        get { return _grid; }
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

    /// <summary>
    /// Whether the world runs by the real clock while the editor's own camera draws it, as on a creator's stage where the creation is
    /// tried; the scene is shown again to have it back as it was.
    /// </summary>
    public bool IsRunning
    {
        get { return _running; }
        set
        {
            if (_running == value || _playing)
            {
                return;
            }

            _running = value;
            if (value)
            {
                Game.Play();
                _lastFrame = Stopwatch.GetTimestamp();
            }
            else
            {
                Game.Stop();
            }
        }
    }

    /// <summary>
    /// The mood the edit picture draws in place of the game's, such as a creator's workshop; null draws the mood the game's direction
    /// lays. Read, never changed.
    /// </summary>
    public LightingMood? DrawnMood
    {
        get { return _drawnMood; }
        set { _drawnMood = value; }
    }

    /// <summary>Whether the edit picture is drawn in Greybox shading: flat, each face one tone by the way it faces, with no sky.</summary>
    public bool IsFlat
    {
        get { return _flat; }
        set
        {
            if (_flat == value)
            {
                return;
            }

            _flat = value;
            HandleSettingsChanged();
        }
    }

    /// <summary>The renderer of the editor's own picture.</summary>
    internal Renderer Renderer
    {
        get { return _view.Renderer; }
    }

    /// <summary>The mood file the View tab edits, laid over the game's mood and lens in the edit picture (<see cref="DirectionManager.TopMood"/>); null for none.</summary>
    public string? MoodPath
    {
        get { return _moodPath; }
        set { _moodPath = value; }
    }

    /// <summary>The mood file laid over the game's own while it plays, as the old editor gave the game the viewport's mood; null plays the game's own.</summary>
    public string? PlayMood
    {
        get { return _playMood; }
        set { _playMood = value; }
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

    /// <summary>Shows the scene file at the path as the text has it, loading it again in place of the scene shown before.</summary>
    public void Show(string path, string text)
    {
        if (_playing)
        {
            return;
        }

        LayFile(path, text);
        _scenePath = path;
        Game.Engine.Resources.DeliverChanges();
        _cut = true;
        if (_scene is not null)
        {
            Game.Scenes.Unload(_scene);
            _scene = null;
        }

        Scene? scene;
        string problem;
        if (Game.Scenes.TryLoad(path, out scene, out problem))
        {
            _scene = scene;
            _problem = string.Empty;
            PlaceCameras();
            ApplyGreyed();
        }
        else
        {
            _problem = problem;
        }
    }

    // A scene loaded or an entity moved puts its cameras at their entities until a frame runs; the overlay is built before the frame,
    // so the cameras on booms are placed now, or the editor would show them at their arms' origins for that frame.
    private void PlaceCameras()
    {
        DirectionManager? direction = Game.Direction;
        if (direction is not null)
        {
            direction.Update(0, false);
        }
    }

    /// <summary>Gives the game a content file as edited, such as an environment, in place of the saved one; it reads it again.</summary>
    public void ShowFile(string path, string text)
    {
        LayFile(path, text);
        Game.Engine.Resources.DeliverChanges();
    }

    /// <summary>Gives the game a file of the editor's own as bytes, such as a clip built in the editor, in place of the one before; it reads it again.</summary>
    public void ShowFile(string path, byte[] contents)
    {
        if (_edited.Add(path))
        {
            _edits.Add(path, contents);
        }
        else
        {
            _edits.Change(path, contents);
        }

        Game.Engine.Resources.DeliverChanges();
    }

    /// <summary>Gives the game a file of the editor's own, such as a preview's model, before anything reads it; it is never changed after.</summary>
    public void AddFile(string path, byte[] contents)
    {
        if (_edited.Add(path))
        {
            _edits.Add(path, contents);
        }
    }

    /// <summary>
    /// Runs one still frame that draws only the view, one of the editor's own on a layer apart such as a preview's, and leaves the edit
    /// picture as it was; false, with nothing drawn, while the game is played.
    /// </summary>
    public bool RenderApart(RenderView view)
    {
        return RenderApart(view, _step);
    }

    /// <summary>
    /// As <see cref="RenderApart(RenderView)"/>, the frame <paramref name="step"/> long by the real clock, so what plays by it, such as
    /// a preview's actor, plays on by as much.
    /// </summary>
    public bool RenderApart(RenderView view, TimeSpan step)
    {
        if (_playing)
        {
            return false;
        }

        bool shown = _view.Enabled;
        _view.Enabled = false;
        bool previewShown = false;
        if (_preview is not null)
        {
            previewShown = _preview.Enabled;
            _preview.Enabled = false;
        }

        view.Enabled = true;
        Game.Engine.Time.Advance(step);
        Game.RunFrame();
        view.Enabled = false;
        _view.Enabled = shown;
        if (_preview is not null)
        {
            _preview.Enabled = previewShown;
        }
        return true;
    }

    /// <summary>Sets the world clock to the hour of its day (day 1 before any), as the Day dock's cursor does; the day's light follows.</summary>
    public void SetHour(float hour)
    {
        int day = Game.Clock.Day;
        if (day < 1)
        {
            day = 1;
        }

        Game.Clock.Set(day, hour);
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
        DestroyPreview(graphics);
        _readback.Dispose();
        if (_shared is not null)
        {
            _shared.Dispose();
            _shared = null;
        }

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
        if (_preview is not null)
        {
            _preview.Enabled = false;
        }

        _previewDrawn = false;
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
    public bool Render(EditorCamera camera, Span<byte> pixels)
    {
        int rowBytes = _width * 4;
        return Render(camera, pixels, rowBytes);
    }

    /// <summary>As <see cref="Render(EditorCamera, Span{byte})"/>, with rows <paramref name="rowPitch"/> bytes apart, such as a bitmap's.</summary>
    public bool Render(EditorCamera camera, Span<byte> pixels, int rowPitch)
    {
        int rowBytes = _width * 4;
        if (rowPitch < rowBytes || pixels.Length < rowPitch * (_height - 1) + rowBytes)
        {
            throw new ArgumentException("The pixels hold less than the picture.", nameof(pixels));
        }

        GpuTexture target;
        if (!RunViewFrame(camera, out target))
        {
            return false;
        }

        GraphicsDevice device = _view.Renderer.Device;
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(target, ResourceState.CopySource);
        commands.CopyTextureToBuffer(target, _readback, 0, 0);
        GpuBuffer? previewReadback = null;
        if (_previewDrawn)
        {
            GpuTexture previewTarget = _preview!.Target!;
            previewReadback = GetPreviewReadback(device, previewTarget);
            commands.Barrier(previewTarget, ResourceState.CopySource);
            commands.CopyTextureToBuffer(previewTarget, previewReadback, 0, 0);
        }

        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        if (previewReadback is not null)
        {
            ReadAll(pixels, rowPitch, rowBytes);
            ReadPreview(pixels, rowPitch, previewReadback);
            return true;
        }

        if (rowPitch == rowBytes && _pitch == rowBytes)
        {
            Span<byte> all = pixels.Slice(0, rowBytes * _height);
            _readback.Read(all, 0);
            return true;
        }

        for (int y = 0; y < _height; y++)
        {
            Span<byte> row = pixels.Slice(y * rowPitch, rowBytes);
            long offset = (long)y * _pitch;
            _readback.Read(row, offset);
        }

        return true;
    }

    private void ReadAll(Span<byte> pixels, int rowPitch, int rowBytes)
    {
        for (int y = 0; y < _height; y++)
        {
            Span<byte> row = pixels.Slice(y * rowPitch, rowBytes);
            long offset = (long)y * _pitch;
            _readback.Read(row, offset);
        }
    }

    /// <summary>Lays the preview's rows read back over the picture's bottom right corner.</summary>
    private void ReadPreview(Span<byte> pixels, int rowPitch, GpuBuffer previewReadback)
    {
        TextureDescription description = _preview!.Target!.Description;
        int x;
        int y;
        GetPreviewCorner(description.Width, description.Height, out x, out y);
        int rowBytes = description.Width * 4;
        for (int row = 0; row < description.Height; row++)
        {
            Span<byte> shown = pixels.Slice(((y + row) * rowPitch) + (x * 4), rowBytes);
            long offset = (long)row * _previewPitch;
            previewReadback.Read(shown, offset);
        }
    }

    private GpuBuffer GetPreviewReadback(GraphicsDevice device, GpuTexture previewTarget)
    {
        if (_previewReadback is not null)
        {
            return _previewReadback;
        }

        TextureDescription texture = previewTarget.Description;
        _previewPitch = texture.Format.GetCopyRowPitch(texture.Width);
        BufferDescription description = new BufferDescription((long)_previewPitch * texture.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        _previewReadback = device.CreateBuffer(in description);
        return _previewReadback;
    }

    private void GetPreviewCorner(int previewWidth, int previewHeight, out int x, out int y)
    {
        x = _width - previewWidth - PreviewMargin;
        y = _height - previewHeight - PreviewMargin;
    }

    /// <summary>
    /// Shows the camera entity's view live in the picture's bottom right corner, a quarter of its width, while editing, as the old
    /// editor did for a selected camera; empty, or an entity with no camera, shows none.
    /// </summary>
    public void SetPreview(string id)
    {
        _previewId = id;
    }

    /// <summary>Directs the preview's view through the camera to preview this frame, making it at its size first; none disables it.</summary>
    private void PreparePreview()
    {
        _previewDrawn = false;
        DirectionManager? direction = Game.Direction;
        Entity camera = Entity.None;
        if (_previewId.Length > 0 && direction is not null)
        {
            camera = FindPlaced(_previewId);
            if (!camera.IsNone && !direction.Cameras.Has(camera))
            {
                camera = Entity.None;
            }
        }

        int width = _width / PreviewShare;
        int height = (int)((long)width * _height / _width);
        if (camera.IsNone || width < PreviewMinimumWidth || height < 1)
        {
            if (_preview is not null)
            {
                _preview.Enabled = false;
                if (direction is not null)
                {
                    direction.Show(_preview, Entity.None);
                }
            }

            return;
        }

        if (_preview is null)
        {
            RenderViewDescription description = new RenderViewDescription(width, height, RenderLayers.World);
            description.OffScreen = true;
            description.Srgb = true;
            RenderManager graphics = Graphics;
            _preview = graphics.CreateView(in description);
            ApplySettings(_preview.Renderer);
        }

        _preview.Enabled = true;
        _preview.Mood = direction!.Mood.Current;
        direction.Show(_preview, camera);
        _previewDrawn = true;
    }

    private void DestroyPreview(RenderManager graphics)
    {
        if (_preview is not null)
        {
            DirectionManager? direction = Game.Direction;
            if (direction is not null)
            {
                direction.Show(_preview, Entity.None);
            }

            graphics.DestroyView(_preview);
            _preview = null;
        }

        if (_previewReadback is not null)
        {
            _previewReadback.Dispose();
            _previewReadback = null;
        }

        _previewDrawn = false;
    }

    /// <summary>Runs a frame, as <see cref="Render(EditorCamera, Span{byte})"/> does, and gives the texture it drew; false once the game asked to end.</summary>
    private bool RunViewFrame(EditorCamera camera, out GpuTexture target)
    {
        LayMood();
        if (_playing)
        {
            TimeSpan elapsed = TakeElapsed();
            Game.Engine.Time.Advance(elapsed);
            if (!Game.RunFrame())
            {
                target = Graphics.MainView.Target!;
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
            if (_drawnMood is not null)
            {
                _view.Mood = _drawnMood;
            }
            else if (direction is not null)
            {
                _view.Mood = direction.Mood.Current;
            }

            PreparePreview();
            TimeSpan step = _step;
            if (_running)
            {
                step = TakeElapsed();
            }

            Game.Engine.Time.Advance(step);
            Game.RunFrame();
            target = _view.Target!;
        }

        return true;
    }

    /// <summary>The time since the frame before by the real clock, a long one cut short.</summary>
    private TimeSpan TakeElapsed()
    {
        long now = Stopwatch.GetTimestamp();
        TimeSpan elapsed = Stopwatch.GetElapsedTime(_lastFrame, now);
        _lastFrame = now;
        if (elapsed > LongestFrame)
        {
            elapsed = LongestFrame;
        }

        return elapsed;
    }

    // The View tab's mood lies over all while editing; while playing, the mood Play was given.
    private void LayMood()
    {
        DirectionManager? direction = Game.Direction;
        if (direction is null)
        {
            return;
        }

        if (_playing)
        {
            direction.TopMood = _playMood;
        }
        else
        {
            direction.TopMood = _moodPath;
        }
    }

    /// <summary>
    /// Whether the device can hand the picture to another graphics API on the GPU (<see cref="RenderShared"/>); otherwise the picture
    /// is read back to the CPU.
    /// </summary>
    public bool CanShare
    {
        get { return _view.Renderer.Device.CanShare; }
    }

    /// <summary>The texture <see cref="RenderShared"/> copies the picture into, made at the view's size on the first frame after a resize.</summary>
    public SharedTexture? Shared
    {
        get { return _shared; }
    }

    /// <summary>
    /// Runs a frame and copies the picture into <see cref="Shared"/> on the GPU, after the importer released the last one and before
    /// Ready is signalled; the CPU never waits for the GPU. Gives whether the shared texture was made anew (it must be imported again)
    /// and whether the frame was handed over (not while the importer still holds an earlier one past the texture's limit);
    /// false from the method, with nothing copied, once the game asked to end.
    /// </summary>
    public bool RenderShared(EditorCamera camera, out bool made, out bool handed)
    {
        made = false;
        handed = false;
        GpuTexture target;
        if (!RunViewFrame(camera, out target))
        {
            return false;
        }

        GraphicsDevice device = _view.Renderer.Device;
        if (_shared is null)
        {
            TextureDescription description = new TextureDescription(_width, _height, PixelFormat.Rgba8UNorm, TextureUsage.CopySource);
            description.Name = "Editor viewport";
            _shared = device.CreateSharedTexture(in description);
            made = true;
        }

        GpuTexture shown = _shared.Texture;
        if (!_shared.BeginFrame())
        {
            return true;
        }

        if (_sharedCommands is null)
        {
            _sharedCommands = new CommandListRing(device, SharedFramesInFlight);
        }

        CommandList commands = _sharedCommands.Next();

        commands.Begin();
        commands.Barrier(target, ResourceState.CopySource);
        commands.Barrier(shown, ResourceState.CopyDestination);
        commands.CopyTexture(target, shown);
        if (_previewDrawn)
        {
            GpuTexture previewTarget = _preview!.Target!;
            TextureDescription previewDescription = previewTarget.Description;
            int x;
            int y;
            GetPreviewCorner(previewDescription.Width, previewDescription.Height, out x, out y);
            commands.Barrier(previewTarget, ResourceState.CopySource);
            commands.CopyTexture(previewTarget, shown, x, y);
        }

        commands.Barrier(shown, ResourceState.CopySource);
        commands.End();
        device.Submit(commands);
        _shared.EndFrame();
        handed = true;
        return true;
    }

    /// <summary>
    /// The id of what is under a pixel of the picture: the nearest body, mesh box or water the ray from the camera hits, else the entity
    /// whose place is seen nearest the pixel within <see cref="PickRadius"/>, such as a light or a camera; empty for nothing.
    /// </summary>
    public string Pick(EditorCamera camera, Vector2 pixel, IReadOnlyList<SceneEntity> entities)
    {
        if (_scene is null)
        {
            return string.Empty;
        }

        Ray ray = camera.GetRay(pixel, _width, _height);
        string hitId = string.Empty;
        float hitDistance = EditorCamera.FarPlane;
        RayHit hit;
        if (Game.Physics.Raycast(in ray, EditorCamera.FarPlane, LayerMask.All, out hit))
        {
            string placedId = FindPlacedAncestor(hit.Entity, entities);
            if (placedId.Length > 0)
            {
                hitId = placedId;
                hitDistance = hit.Distance;
            }
        }

        // What was hit by its body is where that was, not where its box begins: a ground's box reaches over the water in it.
        string bodyId = hitId;
        for (int index = 0; index < entities.Count; index++)
        {
            string id = entities[index].Id;
            float distance;
            if (id != bodyId && TryHitMeshBox(id, in ray, out distance) && distance < hitDistance)
            {
                hitDistance = distance;
                hitId = id;
            }
        }

        WaterExtension? waters;
        Entity water;
        if (Game.Modules.TryGet(out waters) && WaterPicker.TryPick(waters!.Waters, in ray, ref hitDistance, out water))
        {
            string waterId = FindPlacedAncestor(water, entities);
            if (waterId.Length > 0)
            {
                hitId = waterId;
            }
        }

        if (hitId.Length > 0)
        {
            return hitId;
        }

        Matrix4x4 viewProjection = camera.GetViewProjection(_width, _height);
        string nearest = string.Empty;
        float best = PickRadius * PickRadius;
        for (int index = 0; index < entities.Count; index++)
        {
            string id = entities[index].Id;
            Entity entity = FindPlaced(id);
            if (entity.IsNone)
            {
                continue;
            }

            Vector3 position = Game.Transforms.GetWorldPosition(entity);
            Vector2 seen;
            if (!TryProject(in viewProjection, position, _width, _height, out seen))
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

    /// <summary>
    /// The id of the nearest of the shapes under a pixel of the picture, as Greybox picks: a body the ray hits, or the mesh box of a
    /// shape without a body; anything else is seen through. Empty for none.
    /// </summary>
    public string PickShape(EditorCamera camera, Vector2 pixel, IReadOnlyList<SceneEntity> shapes)
    {
        if (_scene is null || shapes.Count == 0)
        {
            return string.Empty;
        }

        Ray ray = camera.GetRay(pixel, _width, _height);
        Span<RayHit> hits = stackalloc RayHit[ShapeHits];
        int count = Game.Physics.RaycastAll(in ray, EditorCamera.FarPlane, LayerMask.All, hits);
        string hitId = string.Empty;
        float hitDistance = EditorCamera.FarPlane;
        for (int index = 0; index < count && hitId.Length == 0; index++)
        {
            string id = FindPlacedAncestor(hits[index].Entity, shapes);
            if (id.Length > 0)
            {
                hitId = id;
                hitDistance = hits[index].Distance;
            }
        }

        for (int index = 0; index < shapes.Count; index++)
        {
            string id = shapes[index].Id;
            Entity entity = FindPlaced(id);
            float distance;
            if (entity.IsNone || Game.Physics.HasBody(entity))
            {
                continue;
            }

            if (TryHitMeshBox(id, in ray, out distance) && distance < hitDistance)
            {
                hitDistance = distance;
                hitId = id;
            }
        }

        return hitId;
    }

    /// <summary>
    /// The id of the first of the entities that is the hit entity or holds it, climbing its parents: a building's wall is made in
    /// code under the building, which is what the scene places. Empty for none.
    /// </summary>
    private string FindPlacedAncestor(Entity hit, IReadOnlyList<SceneEntity> entities)
    {
        Entity current = hit;
        while (!current.IsNone)
        {
            EntityId id = Game.Names.GetId(current);
            if (!id.IsNone)
            {
                string text = id.ToString();
                if (Contains(entities, text))
                {
                    return text;
                }
            }

            current = Game.Transforms.GetParent(current);
        }

        return string.Empty;
    }

    private static bool Contains(IReadOnlyList<SceneEntity> entities, string id)
    {
        for (int index = 0; index < entities.Count; index++)
        {
            if (string.Equals(entities[index].Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How far along the ray it meets the box of the entity's mesh, turned and scaled with the entity; false for no meeting.</summary>
    private bool TryHitMeshBox(string id, in Ray ray, out float distance)
    {
        distance = 0;
        Bounds box;
        if (!TryGetMeshBox(id, out box))
        {
            return false;
        }

        Entity entity = FindPlaced(id);
        Matrix4x4 world = Game.Transforms.GetWorld(entity);
        Matrix4x4 inverse;
        if (!Matrix4x4.Invert(world, out inverse))
        {
            return false;
        }

        Vector3 origin = Vector3.Transform(ray.Origin, inverse);
        Vector3 direction = Vector3.TransformNormal(ray.Direction, inverse);
        float near = 0;
        float far = float.MaxValue;
        if (!ClipSlab(origin.X, direction.X, box.Min.X, box.Max.X, ref near, ref far))
        {
            return false;
        }

        if (!ClipSlab(origin.Y, direction.Y, box.Min.Y, box.Max.Y, ref near, ref far))
        {
            return false;
        }

        if (!ClipSlab(origin.Z, direction.Z, box.Min.Z, box.Max.Z, ref near, ref far))
        {
            return false;
        }

        distance = near;
        return true;
    }

    /// <summary>Narrows the ray's span to where it is between two planes of a box; false when nothing of it is left.</summary>
    private static bool ClipSlab(float origin, float direction, float min, float max, ref float near, ref float far)
    {
        if (MathF.Abs(direction) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        float first = (min - origin) / direction;
        float second = (max - origin) / direction;
        if (first > second)
        {
            float swap = first;
            first = second;
            second = swap;
        }

        near = MathF.Max(near, first);
        far = MathF.Min(far, second);
        return near <= far;
    }

    /// <summary>The pixel, from the picture's top left, a world point shows at; false behind the camera.</summary>
    public static bool TryProject(in Matrix4x4 viewProjection, Vector3 point, int width, int height, out Vector2 pixel)
    {
        Vector4 position = new Vector4(point, 1);
        Vector4 clip = Vector4.Transform(position, viewProjection);
        pixel = Vector2.Zero;
        if (clip.W <= 1e-5f)
        {
            return false;
        }

        float x = clip.X / clip.W;
        float y = clip.Y / clip.W;
        pixel = new Vector2((x + 1) * width / 2, (1 - y) * height / 2);
        return true;
    }

    /// <summary>Where the entity of the id stands in the world and how it is turned, as the game has it; false for none.</summary>
    /// <summary>Where the game shows the camera from this frame, such as the end of its boom; false for an entity with no camera.</summary>
    public bool TryGetCameraPose(string id, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.Zero;
        rotation = Quaternion.Identity;
        DirectionManager? direction = Game.Direction;
        Entity entity = FindPlaced(id);
        if (direction is null || entity.IsNone || !direction.Cameras.Has(entity))
        {
            return false;
        }

        position = direction.Cameras.GetShownPosition(entity);
        rotation = direction.Cameras.GetShownRotation(entity);
        return true;
    }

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

    /// <summary>The entity's world matrix in the game, the identity when the game has no such entity.</summary>
    public Matrix4x4 GetWorldMatrix(string id)
    {
        Entity entity = FindPlaced(id);
        if (entity.IsNone)
        {
            return Matrix4x4.Identity;
        }

        return Game.Transforms.GetWorld(entity);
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
    /// Moves the entity in the game to its place in its entry at once, without loading the scene again, for a drag; the scene is
    /// loaded again at the next edit that is not a move.
    /// </summary>
    public void ShowLive(SceneEntity sceneEntity)
    {
        Entity entity = FindPlaced(sceneEntity.Id);
        if (entity.IsNone || _playing)
        {
            return;
        }

        Transform local = Transform.Identity;
        local.Position = SceneEntity.ReadPosition(sceneEntity.Entry);
        local.Rotation = SceneEntity.ReadRotation(sceneEntity.Entry);
        local.Scale = SceneEntity.ReadScale(sceneEntity.Entry);
        Game.Transforms.SetLocal(entity, in local);
        PlaceCameras();
    }

    /// <summary>
    /// Shows an edit of one row of the entity at once: its kind reads the row again in the game, without loading the scene (a solid
    /// dragged in the mesh editor). False when the game can't, and the scene must be loaded again.
    /// </summary>
    public bool ShowLiveRow(SceneEntity sceneEntity, string kind)
    {
        Entity entity = FindPlaced(sceneEntity.Id);
        JsonNode? row = sceneEntity.Entry[kind];
        if (entity.IsNone || _playing || row is null)
        {
            return false;
        }

        string text = row.ToJsonString();
        JsonElement element;
        using (JsonDocument document = JsonDocument.Parse(text))
        {
            element = document.RootElement.Clone();
        }

        bool read = Game.Scenes.ReadAgain(entity, kind, element);
        ApplyGreyed();
        return read;
    }

    /// <summary>Makes an entity the scene was given in the game at once, without loading the scene; false when the game can't, and the scene must be loaded again.</summary>
    public bool ShowAdded(SceneEntity added)
    {
        if (_scene is null || _playing)
        {
            return false;
        }

        JsonNode entry = added.Entry.DeepClone();
        JsonArray entries = new JsonArray(entry);
        JsonObject file = new JsonObject();
        file[SceneDocument.EntitiesKey] = entries;
        byte[] text = System.Text.Encoding.UTF8.GetBytes(file.ToJsonString());
        string problem;
        bool isAdded = Game.Scenes.TryAdd(_scene, text, out problem);
        ApplyGreyed();
        return isAdded;
    }

    /// <summary>Takes an entity the scene has no longer out of the game at once; false when the game doesn't show it.</summary>
    public bool ShowRemoved(SceneEntity removed)
    {
        Entity entity = FindPlaced(removed.Id);
        if (entity.IsNone || _playing)
        {
            return false;
        }

        Game.Entities.Destroy(entity);
        return true;
    }

    /// <summary>
    /// Draws every look of the scene black and white but the entity's of the id, as while a shape is entered; null draws them all in
    /// colour again. Kept across loads.
    /// </summary>
    public void GreyAllBut(string? id)
    {
        _keptInColour = id;
        ApplyGreyed();
    }

    /// <summary>Hides the look of the entity of the id, as X-ray shows an entered shape as its edges alone; null shows it again. Kept across loads.</summary>
    public void SetSeeThrough(string? id)
    {
        if (string.Equals(id, _seeThrough, StringComparison.Ordinal))
        {
            return;
        }

        _shownAgain = _seeThrough;
        _seeThrough = id;
        ApplyGreyed();
    }

    /// <summary>The id of the entity drawn in colour while the rest is grey, or null when all is in colour.</summary>
    public string? KeptInColour
    {
        get { return _keptInColour; }
    }

    /// <summary>The id of the entity whose look X-ray hides, or null.</summary>
    public string? SeeThrough
    {
        get { return _seeThrough; }
    }

    private void ApplyGreyed()
    {
        RenderManager? graphics = Game.Graphics;
        if (_scene is null || graphics is null)
        {
            return;
        }

        MeshLookTable looks = graphics.Meshes;
        ReadOnlySpan<Entity> entities = _scene.Entities;
        for (int index = 0; index < entities.Length; index++)
        {
            Entity entity = entities[index];
            if (!looks.Has(entity))
            {
                continue;
            }

            EntityId id = Game.Names.GetId(entity);
            bool kept = _keptInColour is null || IsUnderKept(entity);
            MeshFlags flags = looks.GetFlags(entity);
            MeshFlags wanted = flags | MeshFlags.Greyed;
            if (kept)
            {
                wanted = flags & ~MeshFlags.Greyed;
            }

            if (wanted != flags)
            {
                looks.SetFlags(entity, wanted);
            }

            string text = id.ToString();
            if (string.Equals(text, _seeThrough, StringComparison.Ordinal))
            {
                looks.SetVisible(entity, false);
            }
            else if (string.Equals(text, _shownAgain, StringComparison.Ordinal))
            {
                looks.SetVisible(entity, true);
            }
        }

        _shownAgain = null;
    }

    /// <summary>Whether the entity is the one kept in colour or under it, as a building's fittings are.</summary>
    private bool IsUnderKept(Entity entity)
    {
        Entity current = entity;
        while (!current.IsNone)
        {
            EntityId id = Game.Names.GetId(current);
            if (!id.IsNone && string.Equals(id.ToString(), _keptInColour, StringComparison.Ordinal))
            {
                return true;
            }

            current = Game.Transforms.GetParent(current);
        }

        return false;
    }

    private void LayFile(string path, string text)
    {
        if (_edited.Add(path))
        {
            _edits.Add(path, text);
        }
        else
        {
            _edits.Change(path, text);
        }
    }

    /// <summary>The name of the GPU the game draws on.</summary>
    public string AdapterName
    {
        get { return _view.Renderer.Device.AdapterName; }
    }

    /// <summary>How far along the ray the first body it hits stands; false when it hits none.</summary>
    public bool Raycast(Ray ray, out float distance)
    {
        distance = 0;
        RayHit hit;
        if (!Game.Physics.Raycast(in ray, EditorCamera.FarPlane, LayerMask.All, out hit))
        {
            return false;
        }

        distance = hit.Distance;
        return true;
    }

    /// <summary>
    /// Whether the game draws something for the entity of the id: a mesh, an animated actor, a view on a surface or a decal on what it
    /// hangs on, of its own or of a part made in code under it, such as a building's walls or a door's leaf (entities of the scene under
    /// it count as their own).
    /// </summary>
    public bool IsDrawn(string id)
    {
        Entity entity = FindPlaced(id);
        if (entity.IsNone)
        {
            return false;
        }

        return IsDrawnWithParts(entity);
    }

    private bool IsDrawnWithParts(Entity entity)
    {
        RenderManager? graphics = Game.Graphics;
        if (graphics is not null && graphics.Meshes.Has(entity))
        {
            return true;
        }

        if (Game.Animation.Animators.Has(entity))
        {
            return true;
        }

        UIManager? ui = Game.UI;
        if (ui is not null && ui.Screens.Get(entity) is not null)
        {
            return true;
        }

        if (graphics is not null && graphics.Decals.Has(entity) && !Game.Transforms.GetParent(entity).IsNone)
        {
            return true;
        }

        Entity child = Game.Transforms.GetFirstChild(entity);
        while (!child.IsNone)
        {
            if (IsPart(child) && IsDrawnWithParts(child))
            {
                return true;
            }

            child = Game.Transforms.GetNextSibling(child);
        }

        return false;
    }

    // Whether the entity was made in code rather than read from the scene, as a building's wall is.
    private bool IsPart(Entity entity)
    {
        return _scene is null || !_scene.Contains(entity);
    }

    /// <summary>
    /// Whether a system sets the place of the entity of the id, as a building stands a door in its opening (a kind with
    /// <see cref="ComponentKind.PlacesEntity"/>): it is shown where the game puts it and never moved by hand.
    /// </summary>
    public bool IsPlacedByGame(string id)
    {
        Entity entity = FindPlaced(id);
        if (entity.IsNone)
        {
            return false;
        }

        ReadOnlySpan<ComponentKind> kinds = Game.Components.All;
        for (int i = 0; i < kinds.Length; i++)
        {
            if (kinds[i].PlacesEntity && kinds[i].Has(entity))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The box round what the game draws for the entity of the id, its own mesh and those of the parts made under it (a building's
    /// walls, a door's leaf and frame), in the entity's own space; false when nothing is drawn.
    /// </summary>
    public bool TryGetShownBox(string id, out Bounds box)
    {
        box = Bounds.Empty;
        Entity entity = FindPlaced(id);
        RenderManager? graphics = Game.Graphics;
        if (entity.IsNone || graphics is null)
        {
            return false;
        }

        Matrix4x4 world = Game.Transforms.GetWorld(entity);
        Matrix4x4 toOwn;
        if (!Matrix4x4.Invert(world, out toOwn))
        {
            return false;
        }

        AddShownBox(entity, in toOwn, graphics, ref box);
        return box.Min.X <= box.Max.X;
    }

    private void AddShownBox(Entity entity, in Matrix4x4 toOwn, RenderManager graphics, ref Bounds box)
    {
        if (graphics.Meshes.Has(entity))
        {
            Straylight.Engine.Graphics.Meshes.Mesh? mesh = graphics.Meshes.GetMesh(entity);
            if (mesh is not null && mesh.Box.Min.X <= mesh.Box.Max.X)
            {
                Matrix4x4 partToOwn = Game.Transforms.GetWorld(entity) * toOwn;
                Bounds part = mesh.Box.Transform(in partToOwn);
                box = box.Include(in part);
            }
        }

        Entity child = Game.Transforms.GetFirstChild(entity);
        while (!child.IsNone)
        {
            if (IsPart(child))
            {
                AddShownBox(child, in toOwn, graphics, ref box);
            }

            child = Game.Transforms.GetNextSibling(child);
        }
    }

    /// <summary>The box around the mesh the entity of the id draws, in the mesh's own space; false for none.</summary>
    public bool TryGetMeshBox(string id, out Bounds box)
    {
        box = Bounds.Empty;
        Entity entity = FindPlaced(id);
        RenderManager? graphics = Game.Graphics;
        if (entity.IsNone || graphics is null || !graphics.Meshes.Has(entity))
        {
            return false;
        }

        Straylight.Engine.Graphics.Meshes.Mesh? mesh = graphics.Meshes.GetMesh(entity);
        if (mesh is null)
        {
            return false;
        }

        box = mesh.Box;
        return box.Min.X <= box.Max.X;
    }

    /// <summary>
    /// The component of the entity of the id as its kind writes it, every value the scene file left out at its default; null when the
    /// game has no such kind or the entity has no row of it.
    /// </summary>
    public JsonObject? WriteRow(string id, string kind)
    {
        EntityId parsed;
        if (!EntityId.TryParse(id, out parsed))
        {
            return null;
        }

        Entity entity = Game.Names.Find(parsed);
        ComponentKind? found = Game.Components.Find(kind);
        if (entity.IsNone || found is null || !found.Has(entity))
        {
            return null;
        }

        System.IO.MemoryStream stream = new System.IO.MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            found.Write(entity, writer);
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(stream.ToArray());
        }
        catch (JsonException)
        {
            return null;
        }

        return node as JsonObject;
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
        GraphicsManager? engineGraphics = Game.Engine.Graphics;
        if (engineGraphics is not null)
        {
            engineGraphics.Settings.Changed -= HandleSettingsChanged;
        }

        RenderView view = _view;
        view.Renderer.Device.WaitIdle();
        _readback.Dispose();
        if (_previewReadback is not null)
        {
            _previewReadback.Dispose();
        }

        if (_shared is not null)
        {
            _shared.Dispose();
        }

        if (_sharedCommands is not null)
        {
            _sharedCommands.Dispose();
        }

        Game.Dispose();
        _setup.Dispose();
    }

    /// <summary>Whether the editor's view draws the part of the picture.</summary>
    public bool GetSwitch(ViewSwitchType type)
    {
        return _switches[(int)type];
    }

    /// <summary>Lets the editor's view draw the part of the picture or leave it out, until changed again.</summary>
    public void SetSwitch(ViewSwitchType type, bool on)
    {
        _switches[(int)type] = on;
        HandleSettingsChanged();
    }

    /// <summary>Every part is drawn at first.</summary>
    private void ReadSwitches()
    {
        for (int index = 0; index < _switches.Length; index++)
        {
            _switches[index] = true;
        }
    }

    // The project's graphics settings as an editor viewport takes them (r.ViewportAntiAliasing for its anti-aliasing), then the view's own
    // switches: the sky, the canvas, and the depth fade only where the settings draw it too.
    private void ApplySettings(Renderer renderer)
    {
        GraphicsManager? engineGraphics = Game.Engine.Graphics;
        if (engineGraphics is not null)
        {
            engineGraphics.Settings.ApplyToViewport(renderer);
        }

        renderer.Sky = _switches[(int)ViewSwitchType.Sky];
        renderer.Canvas = _switches[(int)ViewSwitchType.Canvas];
        renderer.FlatLook = false;
        if (_flat && renderer == _view.Renderer)
        {
            renderer.Sky = false;
            renderer.FlatLook = true;
        }
        if (!_switches[(int)ViewSwitchType.DepthFades])
        {
            renderer.DepthFades = false;
        }
    }

    private void HandleSettingsChanged()
    {
        ApplySettings(_view.Renderer);
        if (_preview is not null)
        {
            ApplySettings(_preview.Renderer);
        }
    }

    private RenderView MakeView(RenderManager graphics, int width, int height)
    {
        RenderViewDescription description = new RenderViewDescription(width, height, RenderLayers.World);
        description.OffScreen = true;
        description.Srgb = true;
        RenderView view = graphics.CreateView(in description);
        ApplySettings(view.Renderer);
        GraphicsDevice device = view.Renderer.Device;
        _grid = new GridPass(device, Game.Engine.Resources, view.Renderer.ColorFormat);
        _overlay = new OverlayPass(device, Game.Engine.Resources, view.Renderer.ColorFormat);
        view.Renderer.AddPass(_grid);
        view.Renderer.AddPass(_overlay);
        UIManager? ui = Game.UI;
        if (ui is not null)
        {
            ui.DrawScreensWith(view.Renderer);
        }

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

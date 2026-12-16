using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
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
/// The game made by its setup with no window, no sound and no hands, never playing, which draws the open scene from the editor's
/// camera into a picture of its own and copies it to the CPU for the viewport. The open scene is read from the editor's copy, so
/// an edit shows before it is saved.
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

    public EditorView(GameSetup setup, string builtContent, int width, int height, ILogOutput[] log)
    {
        _setup = setup;
        GameOptions options = new GameOptions();
        setup.Configure(options, builtContent);
        options.Engine.ManualTime = true;
        options.Engine.Log.Outputs = log;
        options.Engine.Graphics = new GraphicsOptions();
        options.Engine.Sound = null;
        options.Engine.Input = false;
        options.InputMap = null;
        options.UserBindingsFile = null;
        options.Interface = false;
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
        _readback = MakeReadback(out _pitch);
        _cut = true;
    }

    /// <summary>Runs a frame, the world still, and copies the picture from the camera into the pixels: 4 bytes each, red first, row by row.</summary>
    public void Render(OrbitCamera camera, Span<byte> pixels)
    {
        int rowBytes = _width * 4;
        if (pixels.Length < rowBytes * _height)
        {
            throw new ArgumentException("The pixels hold less than the picture.", nameof(pixels));
        }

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
        GpuTexture target = _view.Target!;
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

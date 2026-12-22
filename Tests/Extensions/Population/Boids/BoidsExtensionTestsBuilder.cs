using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Graphics.Tests;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Boids.Tests;

/// <summary>
/// A playing game with the Boids extension, its scene in memory: a flock of twelve on the entity with id 1, whose batch a test gives.
/// It draws off screen into a 64 by 64 view on whatever GPU there is, and skips the test where there is none. Disposing it fails the
/// test on any error logged.
/// </summary>
public sealed class BoidsExtensionTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;

    private const string Scene = """
        { "entities": [ { "id": "0000000000000001", "name": "Birds", "transform": { "position": [3, 10, 0] }, "flock": { "count": 12 } } ] }
        """;

    private readonly MemoryFileSource _files = new MemoryFileSource("content");
    private readonly MemoryLogOutput _output = new MemoryLogOutput(64, 8192);
    private bool _graphics = true;
    private bool _playing = true;
    private Game? _game;

    public BoidsExtension Extension { get; } = new BoidsExtension();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Entity Birds
    {
        get
        {
            return Game.Names.Find(new EntityId(1));
        }
    }

    public Instance[] Copies
    {
        get
        {
            InstanceBatchTable batches = Game.Graphics!.Batches;
            return batches.GetCopies(batches.Get(Birds)).ToArray();
        }
    }

    public BoidsExtensionTestsBuilder WithoutGraphics()
    {
        _graphics = false;
        return this;
    }

    public BoidsExtensionTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    public Game Build()
    {
        _files.Add("Start.slscene", Scene);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { _output };
        options.Engine.Resources.Sources = new IFileSource[] { _files, new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")) };
        options.Presentation = _graphics;
        if (_graphics)
        {
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        }

        options.Modules = new GameModule[] { Extension };
        options.StartScene = "Start.slscene";
        options.StartPlaying = _playing;
        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_game.Graphics is not null)
        {
            _game.Graphics.MainView.Renderer.RayTracing = false;
        }

        return _game;
    }

    /// <summary>A batch of small boxes with one copy on the flock's entity, as a scene's <c>instanceBatch</c> gives it.</summary>
    public void AddBatch()
    {
        MeshData box = Boxes.MakeData(new Vector3(0.2f), 1);
        Mesh mesh = Game.Engine.Graphics!.Meshes.Add("Bird", box);
        Instance[] copies = new Instance[] { new Instance(Vector3.Zero, 0, 1, 0, 0) };
        Game.Graphics!.Batches.AddTo(Birds, mesh, default, copies, 0.5f, 1);
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            Game.RunFrame();
        }
    }

    public void Dispose()
    {
        if (_game is null)
        {
            return;
        }

        _game.Dispose();
        for (int i = 0; i < _output.Count; i++)
        {
            bool isError = _output.GetLevel(i) >= LogLevel.Error;
            isError.Should().BeFalse(new string(_output.GetText(i)));
        }
    }
}

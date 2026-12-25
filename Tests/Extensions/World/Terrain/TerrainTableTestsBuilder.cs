using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Terrain.Tests;

/// <summary>
/// A game with the Terrain extension and a ground made in memory at an entity's place: one tile of half-metre cells with the layers
/// Grass, Dirt and Rock unless told otherwise. It draws nothing unless asked to, then off screen on whatever GPU there is, and skips
/// the test where there is none. Disposing it fails the test on any error logged.
/// </summary>
public sealed class TerrainTableTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;

    private const string Tags = "{ \"tags\": [ \"Surface.Grass\", \"Surface.Dirt\", \"Surface.Stone\" ] }";

    private readonly TerrainHead _head = new TerrainHead();
    private readonly MemoryLogOutput _output = new MemoryLogOutput(1024, 1024 * 1024);
    private Vector3 _place;
    private string? _scene;
    private RenderViewDescription? _view;
    private bool _playing = true;
    private Game? _game;

    public static readonly Vector3 GrassColor = new Vector3(0.2f, 0.3f, 0.1f);
    public static readonly Vector3 DirtColor = new Vector3(0.3f, 0.2f, 0.15f);
    public static readonly Vector3 RockColor = new Vector3(0.35f, 0.35f, 0.3f);

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public TerrainExtension Extension { get; } = new TerrainExtension();

    public TerrainModifiers Modifiers
    {
        get
        {
            return Extension.Modifiers;
        }
    }

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public TerrainTable Table
    {
        get
        {
            return Extension.Table;
        }
    }

    public TerrainTableTestsBuilder WithTiles(int x, int z)
    {
        _head.TilesX = x;
        _head.TilesZ = z;
        return this;
    }

    public TerrainTableTestsBuilder WithCell(float cell)
    {
        _head.Cell = cell;
        return this;
    }

    public TerrainTableTestsBuilder WithMaterial(string path)
    {
        _head.Material = path;
        return this;
    }

    public TerrainTableTestsBuilder At(Vector3 place)
    {
        _place = place;
        return this;
    }

    /// <summary>The game loads this scene's entities and makes no ground of its own.</summary>
    public TerrainTableTestsBuilder WithScene(string entities)
    {
        _scene = "{ \"entities\": [ " + entities + " ] }";
        return this;
    }

    public TerrainTableTestsBuilder WithFiles(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    public TerrainTableTestsBuilder WithView(int width, int height)
    {
        _view = new RenderViewDescription(width, height, RenderLayers.World);
        return this;
    }

    public TerrainTableTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    public TerrainTable Build()
    {
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { _output };
        options.Engine.Resources.Sources = new IFileSource[] { new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")), Files };
        options.TagsFile = "Tags.sltags";
        options.Modules = new GameModule[] { Extension };
        options.StartPlaying = _playing;
        options.Presentation = _view is not null;
        if (_view is not null)
        {
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.MainView = _view.Value;
        }

        if (_scene is not null)
        {
            Files.Add("Start.slscene", _scene);
            options.StartScene = "Start.slscene";
        }

        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_scene is null)
        {
            Create();
        }

        return Table;
    }

    /// <summary>A new entity for a modifier to belong to, by the id its scene file would give it.</summary>
    public Entity AddOwner(ulong id)
    {
        Entity owner = Game.Entities.Create();
        Game.Transforms.Add(owner, Transform.Identity, Entity.None);
        Game.Names.Set(owner, new EntityId(id), "Owner");
        return owner;
    }

    /// <summary>A flat ground at a new entity's place.</summary>
    public Entity Create()
    {
        Entity ground = Game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = _place;
        Game.Transforms.Add(ground, in place, Entity.None);
        Game.Names.Set(ground, new EntityId(1000000 + (ulong)Game.Entities.Count), "Ground");
        TerrainLayer[] layers = new TerrainLayer[]
        {
            new TerrainLayer("Grass", Game.Tags.Get("Surface.Grass"), GrassColor),
            new TerrainLayer("Dirt", Game.Tags.Get("Surface.Dirt"), DirtColor),
            new TerrainLayer("Rock", Game.Tags.Get("Surface.Stone"), RockColor),
        };
        _head.SetLayers(layers);
        Table.Create(ground, _head);
        return ground;
    }

    /// <summary>Shapes the whole base by the samples' places on the ground, in metres from its corner, and makes it final.</summary>
    public void Shape(Func<float, float, float> height)
    {
        Span<float> heights = Table.BaseHeights;
        for (int z = 0; z < Table.SamplesZ; z++)
        {
            for (int x = 0; x < Table.SamplesX; x++)
            {
                heights[(z * Table.SamplesX) + x] = height(x * Table.Cell, z * Table.Cell);
            }
        }

        Table.MarkChanged(0, 0, Table.SamplesX - 1, Table.SamplesZ - 1, TerrainDataType.Heights);
        Table.SettleNow();
    }

    /// <summary>Paints one sample's layers.</summary>
    public void Paint(int x, int z, int below, int over, int blend)
    {
        Table.BaseControl[(z * Table.SamplesX) + x] = (uint)(below | (over << 8) | (blend << 16));
        Table.MarkChanged(x, z, x, z, TerrainDataType.Control);
        Table.SettleNow();
    }

    /// <summary>Paints every sample with one layer.</summary>
    public void PaintAll(int layer)
    {
        Table.BaseControl.Fill((uint)layer);
        Table.MarkChanged(0, 0, Table.SamplesX - 1, Table.SamplesZ - 1, TerrainDataType.Control);
        Table.SettleNow();
    }

    public void CutCell(int x, int z)
    {
        Table.BaseCells[(z * (Table.SamplesX - 1)) + x] = 1;
        Table.MarkChanged(x, z, x, z, TerrainDataType.Cells);
        Table.SettleNow();
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            Game.RunFrame();
        }
    }

    /// <summary>The warnings and errors logged so far, a line each.</summary>
    public string Warnings()
    {
        Game.Engine.Log.Flush();
        List<string> lines = new List<string>();
        for (int i = 0; i < _output.Count; i++)
        {
            if (_output.GetLevel(i) >= LogLevel.Warning)
            {
                lines.Add(new string(_output.GetText(i)));
            }
        }

        return string.Join("\n", lines);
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

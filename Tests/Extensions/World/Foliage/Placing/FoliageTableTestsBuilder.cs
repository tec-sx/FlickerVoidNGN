using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Foliage.Tests.Placing;

/// <summary>
/// A game with the Foliage extension on a flat ground of 256 by 256 metres about the world's middle, or on none, and three plants: an
/// oak, a bush and grass. It draws nothing unless asked to, then off screen, and skips the test where no GPU is. Disposing it fails
/// the test on any error logged.
/// </summary>
public sealed class FoliageTableTestsBuilder : IDisposable
{
    public const string Oak = "Foliage/Oak.slfoliage";
    public const string Bush = "Foliage/Bush.slfoliage";
    public const string Grass = "Foliage/Grass.slfoliage";

    private readonly MemoryLogOutput _output = new MemoryLogOutput(1024, 1024 * 1024);
    private readonly TerrainExtension _terrain = new TerrainExtension();
    private bool _hasGround = true;
    private bool _draws;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public WaterExtension Water { get; } = new WaterExtension();

    public FoliageExtension Extension { get; } = new FoliageExtension();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public FoliageTable Table
    {
        get
        {
            return Extension.Plants;
        }
    }

    public TerrainTable Terrain
    {
        get
        {
            return _terrain.Table;
        }
    }

    public FoliageTableTestsBuilder WithoutGround()
    {
        _hasGround = false;
        return this;
    }

    public FoliageTableTestsBuilder Drawing()
    {
        _draws = true;
        return this;
    }

    public FoliageTable Build()
    {
        Files.Add("Tags.sltags", "{ \"tags\": [ \"Plant.Tree\", \"Plant.Tree.Oak\", \"Plant.Low\", \"Plant.Reed\", \"Surface.Grass\" ] }");
        Files.Add(Oak, "{ \"habit\": \"Round\", \"species\": \"Plant.Tree.Oak\", \"variants\": 2 }");
        Files.Add(Bush, "{ \"habit\": \"Bush\", \"species\": \"Plant.Low\", \"variants\": 1 }");
        Files.Add(Grass, "{ \"habit\": \"Grass\", \"species\": \"Plant.Low\", \"variants\": 1 }");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { _output };
        options.Engine.Resources.Sources = new IFileSource[] { new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")), Files };
        options.TagsFile = "Tags.sltags";
        options.Saves = SavesFolder;
        options.Modules = new GameModule[] { _terrain, Water, Extension };
        options.StartPlaying = true;
        options.Presentation = _draws;
        if (_draws)
        {
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        }

        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
        }

        if (_hasGround)
        {
            TerrainHead head = new TerrainHead();
            head.TilesX = 4;
            head.TilesZ = 4;
            head.Cell = 1;
            TerrainLayer[] layers = new TerrainLayer[]
            {
                new TerrainLayer("Grass", Game.Tags.Get("Surface.Grass"), new Vector3(0.2f, 0.3f, 0.1f)),
                new TerrainLayer("Path", Game.Tags.Get("Surface.Grass"), new Vector3(0.3f, 0.2f, 0.1f)),
            };
            head.SetLayers(layers);
            Entity ground = AddEntity(new Vector3(-128, 0, -128));
            _terrain.Table.Create(ground, head);
            Run(2);
        }

        return Extension.Plants;
    }

    public Entity AddEntity(Vector3 position)
    {
        Entity entity = Game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        Game.Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    /// <summary>An empty field on a new entity, by a palette.</summary>
    internal FoliageField AddField(string path, params PlantRule[] palette)
    {
        Entity entity = AddEntity(Vector3.Zero);
        ref FoliageSource source = ref Table.Sources.Add(entity);
        source = default;
        source.Rules = palette;
        source.Field = new FoliageField();
        source.Field.Path = path;
        return source.Field;
    }

    /// <summary>One plant where a new entity stands.</summary>
    public Entity AddPlant(string plant, Vector3 position)
    {
        Entity entity = AddEntity(position);
        ref FoliageSource source = ref Table.Sources.Add(entity);
        source = default;
        source.IsSingle = true;
        source.Rules = new PlantRule[] { Rule(plant, 0, 1) };
        source.Variant = 0;
        source.Scale = 1;
        return entity;
    }

    /// <summary>A square of so many metres about a new entity, filled by the rules.</summary>
    internal Entity AddScatter(float side, params PlantRule[] rules)
    {
        Entity entity = AddEntity(Vector3.Zero);
        ref FoliageSource source = ref Table.Sources.Add(entity);
        source = default;
        source.Rules = rules;
        source.Size = new Vector2(side);
        source.Height = 50;
        return entity;
    }

    internal static PlantRule Rule(string plant, float spacing, float density)
    {
        PlantRule rule = PlantRule.Of(plant);
        rule.Spacing = spacing;
        rule.Density = density;
        return rule;
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            Game.RunFrame();
        }
    }

    /// <summary>The main view's pixels, row by row.</summary>
    public uint[] ReadPicture()
    {
        GraphicsDevice device = Game.Engine.Graphics!.Device;
        GpuTexture texture = Game.Graphics!.MainView.Target!;
        int size = texture.Description.Width;
        int pitch = texture.Description.Format.GetCopyRowPitch(size);
        using GpuBuffer readback = device.CreateBuffer(new BufferDescription((long)pitch * size, BufferUsage.CopyDestination, MemoryLocation.Readback));
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        uint[] pixels = new uint[size * size];
        for (int y = 0; y < size; y++)
        {
            readback.Read(MemoryMarshal.AsBytes(pixels.AsSpan(y * size, size)), (long)y * pitch);
        }

        return pixels;
    }

    /// <summary>The places of all plants in a disc, by their names.</summary>
    public Dictionary<PlantId, Vector3> Find(float radius)
    {
        PlantHit[] found = new PlantHit[64];
        Dictionary<PlantId, Vector3> places = new Dictionary<PlantId, Vector3>();
        for (float z = -radius; z <= radius; z += 2)
        {
            for (float x = -radius; x <= radius; x += 2)
            {
                int count = Table.FindNear(new Vector3(x, 0, z), 1.5f, found);
                for (int i = 0; i < count; i++)
                {
                    places[found[i].Plant] = found[i].Position;
                }
            }
        }

        return places;
    }

    public int CountWarnings(string about)
    {
        Game.Engine.Log.Flush();
        int count = 0;
        for (int i = 0; i < _output.Count; i++)
        {
            if (_output.GetLevel(i) == LogLevel.Warning && _output.GetText(i).ToString().Contains(about, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    public void Dispose()
    {
        if (_game is null)
        {
            return;
        }

        _game.Engine.Log.Flush();
        List<string> errors = new List<string>();
        for (int i = 0; i < _output.Count; i++)
        {
            if (_output.GetLevel(i) >= LogLevel.Error)
            {
                errors.Add(_output.GetText(i).ToString());
            }
        }

        _game.Dispose();
        errors.Should().BeEmpty();
    }
}

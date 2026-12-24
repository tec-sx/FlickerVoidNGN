using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Tests;

/// <summary>
/// A game with the Water extension, headless, and with the Terrain's when a test shapes a ground: the bodies of water are added by the
/// test or read from a scene. Disposing it fails the test on any error logged.
/// </summary>
public sealed class WaterTableTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;

    /// <summary>The ground is a square of this side round the world's middle, a sample each half metre.</summary>
    public const float GroundSide = 64;

    private readonly MemoryLogOutput _output = new MemoryLogOutput(1024, 1024 * 1024);
    private readonly MemoryFileSource _files = new MemoryFileSource("content");
    private Func<float, float, float>? _heights;
    private string? _scene;
    private bool _playing = true;
    private bool _draws;
    private ulong _nextId = 1000;
    private Game? _game;

    public WaterExtension Extension { get; } = new WaterExtension();

    public TerrainExtension Terrain { get; } = new TerrainExtension();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public WaterTable Waters
    {
        get
        {
            return Extension.Waters;
        }
    }

    /// <summary>A Terrain whose height at a place of the world is the function's.</summary>
    public WaterTableTestsBuilder WithGround(Func<float, float, float> heights)
    {
        _heights = heights;
        return this;
    }

    public WaterTableTestsBuilder WithScene(string entities)
    {
        _scene = "{ \"entities\": [ " + entities + " ] }";
        return this;
    }

    /// <summary>A game that draws off screen; the test is skipped where no GPU is.</summary>
    public WaterTableTestsBuilder Drawing()
    {
        _draws = true;
        return this;
    }

    public WaterTableTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    public WaterTable Build()
    {
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { _output };
        options.Engine.Resources.Sources = new IFileSource[] { new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")), _files };
        options.Presentation = _draws;
        if (_draws)
        {
            options.Engine.Graphics = new GraphicsOptions();
            options.Engine.Graphics.Device.PipelineCacheFolder = null;
            options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        }

        options.StartPlaying = _playing;
        options.Modules = _heights is null ? new GameModule[] { Extension } : new GameModule[] { Terrain, Extension };
        if (_scene is not null)
        {
            _files.Add("Start.slscene", _scene);
            options.StartScene = "Start.slscene";
        }

        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
        }

        if (_heights is not null)
        {
            Shape(_heights);
        }

        return Waters;
    }

    /// <summary>A lake round a place, a circle of the radius at its height.</summary>
    public Entity AddLake(Vector3 middle, float radius, float depth = 2, bool carves = false)
    {
        Entity lake = AddEntity(middle);
        WaterShape shape = new WaterShape();
        shape.Type = WaterShapeType.Lake;
        shape.Outline = Circle(radius);
        shape.Depth = depth;
        shape.Carves = carves;
        Waters.Add(lake, shape).Should().BeTrue();
        return lake;
    }

    public Entity AddRiver(params RiverPoint[] points)
    {
        return AddRiver(false, points);
    }

    public Entity AddRiver(bool carves, params RiverPoint[] points)
    {
        Entity river = AddEntity(Vector3.Zero);
        WaterShape shape = new WaterShape();
        shape.Points = points;
        shape.Carves = carves;
        Waters.Add(river, shape).Should().BeTrue();
        return river;
    }

    public static RiverPoint Point(float x, float y, float z, float width = 4, float depth = 1, float speed = 1)
    {
        RiverPoint point = new RiverPoint();
        point.Position = new Vector3(x, y, z);
        point.Width = width;
        point.Depth = depth;
        point.Speed = speed;
        return point;
    }

    /// <summary>Moves what stands somewhere up or down to a height.</summary>
    public void Lift(Entity entity, float height)
    {
        Transform place = Game.Transforms.GetLocal(entity);
        place.Position.Y = height;
        Game.Transforms.SetLocal(entity, in place);
    }

    /// <summary>Still ground: a box whose top is at the place.</summary>
    public Entity AddFloor(Vector3 top, Vector3 half)
    {
        Entity floor = AddEntity(top - new Vector3(0, half.Y, 0));
        ShapeHandle shape = Game.Physics.Shapes.AddBox(half);
        BodyDescription body = BodyDescription.Of(BodyKindType.Static, shape);
        Game.Physics.AddBody(floor, in body);
        return floor;
    }

    public Entity AddCrate(Vector3 place, Vector3 half, float mass)
    {
        Entity crate = AddEntity(place);
        ShapeHandle shape = Game.Physics.Shapes.AddBox(half);
        BodyDescription body = BodyDescription.Of(BodyKindType.Dynamic, shape);
        body.Mass = mass;
        Game.Physics.AddBody(crate, in body);
        return crate;
    }

    public Entity AddEntity(Vector3 place)
    {
        Entity entity = Game.Entities.Create();
        Transform transform = Transform.Identity;
        transform.Position = place;
        Game.Transforms.Add(entity, in transform, Entity.None);
        Game.Names.Set(entity, new EntityId(_nextId), "Thing");
        _nextId++;
        return entity;
    }

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            Game.RunFrame();
        }
    }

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

    /// <summary>Shapes the whole ground anew.</summary>
    public void Shape(Func<float, float, float> heights)
    {
        TerrainTable table = Terrain.Table;
        if (!table.HasGround)
        {
            TerrainHead head = new TerrainHead();
            head.Cell = 0.5f;
            head.TilesX = 2;
            head.TilesZ = 2;
            head.SetLayers(new TerrainLayer[] { new TerrainLayer("Grass", Game.Tags.Declare("Surface.Grass"), Vector3.One) });
            Entity ground = AddEntity(new Vector3(-GroundSide / 2, 0, -GroundSide / 2));
            table.Create(ground, head);
        }

        for (int z = 0; z < table.SamplesZ; z++)
        {
            for (int x = 0; x < table.SamplesX; x++)
            {
                table.BaseHeights[(z * table.SamplesX) + x] = heights((x * table.Cell) - (GroundSide / 2), (z * table.Cell) - (GroundSide / 2));
            }
        }

        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Heights);
        table.SettleNow();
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

    private static Vector2[] Circle(float radius)
    {
        Vector2[] corners = new Vector2[24];
        for (int i = 0; i < corners.Length; i++)
        {
            float turn = MathF.Tau * i / corners.Length;
            corners[i] = new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * radius;
        }

        return corners;
    }
}

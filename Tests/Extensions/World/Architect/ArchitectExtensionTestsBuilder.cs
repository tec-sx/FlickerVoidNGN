using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>
/// A game with the Architect extension and no GPU, run in frames of a fiftieth of a second. Content is files in memory over the
/// content built beside the tests (the plain pack under <c>Extensions/Architect</c>). Disposing it fails the test on any error logged.
/// </summary>
public sealed class ArchitectExtensionTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;

    public const string BuildingId = "00000000000000b1";

    /// <summary>The room of six metres by four the kind starts with, its walls 5 to 8 round the corners 1 to 4, and the openings given.</summary>
    public static string Room(string openings)
    {
        return "{ \"wall\": 0.3, \"floor\": 0.2, \"storeys\": [ { \"level\": 0, \"height\": 3, " +
            "\"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 6, \"z\": 0 }, { \"id\": 3, \"x\": 6, \"z\": 4 }, { \"id\": 4, \"x\": 0, \"z\": 4 } ], " +
            "\"walls\": [ { \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": 6, \"from\": 2, \"to\": 3, \"outside\": true }, " +
            "{ \"id\": 7, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true } ], " +
            "\"openings\": [ " + openings + " ], \"rooms\": [ { \"name\": \"Room\", \"x\": 3, \"z\": 2 } ] } ] }";
    }

    /// <summary>
    /// The room of six metres by four split by an inner wall 13 at x 3 into two areas, with or without its left outside wall 8; the
    /// front is walls 5 and 11 and the back walls 7 and 12, meeting the inner wall at corners 9 and 10.
    /// </summary>
    public static string TwoRooms(bool closed)
    {
        string left = string.Empty;
        if (closed)
        {
            left = "{ \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true }, ";
        }

        return "{ \"wall\": 0.3, \"floor\": 0.2, \"storeys\": [ { \"level\": 0, \"height\": 3, " +
            "\"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 6, \"z\": 0 }, { \"id\": 3, \"x\": 6, \"z\": 4 }, { \"id\": 4, \"x\": 0, \"z\": 4 }, " +
            "{ \"id\": 9, \"x\": 3, \"z\": 0 }, { \"id\": 10, \"x\": 3, \"z\": 4 } ], " +
            "\"walls\": [ { \"id\": 5, \"from\": 1, \"to\": 9, \"outside\": true }, { \"id\": 11, \"from\": 9, \"to\": 2, \"outside\": true }, " +
            "{ \"id\": 6, \"from\": 2, \"to\": 3, \"outside\": true }, { \"id\": 7, \"from\": 3, \"to\": 10, \"outside\": true }, " +
            "{ \"id\": 12, \"from\": 10, \"to\": 4, \"outside\": true }, " + left + "{ \"id\": 13, \"from\": 9, \"to\": 10 } ], " +
            "\"openings\": [], \"rooms\": [ { \"name\": \"Room\", \"x\": 4.5, \"z\": 2 } ] } ] }";
    }

    /// <summary>One storey of a box of eight metres by six, its walls numbered from <paramref name="first"/>, with what else it has.</summary>
    public static string Storey(int id, string level, string height, int first, string more)
    {
        string text = "{ \"id\": " + id + ", \"level\": " + level + ", \"height\": " + height + ", " +
            "\"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 8, \"z\": 0 }, { \"id\": 3, \"x\": 8, \"z\": 6 }, { \"id\": 4, \"x\": 0, \"z\": 6 } ], " +
            "\"walls\": [ { \"id\": W0, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": W1, \"from\": 2, \"to\": 3, \"outside\": true }, " +
            "{ \"id\": W2, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": W3, \"from\": 4, \"to\": 1, \"outside\": true } ]";
        for (int i = 0; i < 4; i++)
        {
            text = text.Replace("W" + i, (first + i).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (more.Length > 0)
        {
            text = text + ", " + more;
        }

        return text + " }";
    }

    /// <summary>A plan of the storeys, with what the building has beside them.</summary>
    public static string House(string storeys, string more)
    {
        string text = "{ \"wall\": 0.3, \"floor\": 0.2, \"storeys\": [ " + storeys + " ]";
        if (more.Length > 0)
        {
            text = text + ", " + more;
        }

        return text + " }";
    }

    /// <summary>Two storeys, the ground 3 m high with what is given and the upper one at 3.2 m.</summary>
    public static string TwoStoreys(string ground, string upper)
    {
        return House(Storey(0, "0", "3", 5, ground) + ", " + Storey(1, "3.2", "2.8", 15, upper), string.Empty);
    }

    /// <summary>Somebody who walks at 1.5 m a second.</summary>
    public static string Walker(string id, float x, float y, float z)
    {
        string place = string.Format(System.Globalization.CultureInfo.InvariantCulture, "[{0}, {1}, {2}]", x, y, z);
        return "{ \"id\": \"" + id + "\", \"name\": \"Walker\", \"transform\": { \"position\": " + place + " }, \"mover\": { \"speed\": 1.5 } }";
    }

    private string? _scene;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public ArchitectExtension Extension { get; } = new ArchitectExtension();

    public TerrainExtension? Terrain { get; private set; }

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public BuildingTable Buildings
    {
        get
        {
            return Extension.Buildings;
        }
    }

    /// <summary>A scene of the building and the entries given after it, each a whole entry.</summary>
    public ArchitectExtensionTestsBuilder WithBuilding(string plan, string entries)
    {
        string scene = "{ \"entities\": [ { \"id\": \"" + BuildingId + "\", \"name\": \"House\", \"building\": " + plan + " }";
        if (entries.Length > 0)
        {
            scene = scene + ", " + entries;
        }

        scene = scene + " ] }";
        Files.Add("Start.slscene", scene);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>A ground of thirty-two metres a side from the middle's corner at -10, -10, which <see cref="ShapeGround"/> makes.</summary>
    public ArchitectExtensionTestsBuilder WithTerrain()
    {
        Terrain = new TerrainExtension();
        return this;
    }

    /// <summary>Makes the ground, rising 10 cm a metre along x from its corner.</summary>
    public TerrainTable ShapeGround()
    {
        Entity ground = Game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = new Vector3(-10, 0, -10);
        Game.Transforms.Add(ground, in place, Entity.None);
        TerrainTable table = Terrain!.Table;
        TerrainHead head = new TerrainHead();
        TerrainLayer grass = new TerrainLayer("Grass", Tag.None, new Vector3(0.2f, 0.3f, 0.1f));
        TerrainLayer yard = new TerrainLayer("Yard", Tag.None, new Vector3(0.3f, 0.3f, 0.3f));
        head.SetLayers(new TerrainLayer[] { grass, yard });
        table.Create(ground, head);
        for (int i = 0; i < table.BaseHeights.Length; i++)
        {
            table.BaseHeights[i] = i % table.SamplesX * table.Cell * 0.1f;
        }

        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Heights);
        table.SettleNow();
        return table;
    }

    public Game Build()
    {
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
        options.Presentation = false;
        options.Seed = 3;
        options.Modules = new GameModule[] { Extension };
        if (Terrain is not null)
        {
            options.Modules = new GameModule[] { Terrain, Extension };
        }

        options.StartScene = _scene;
        options.StartPlaying = true;
        _game = Game.Create(options);
        return _game;
    }

    /// <summary>Frames of a fiftieth of a second for the seconds given.</summary>
    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            _game.RunFrame();
        }
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public Entity Building
    {
        get
        {
            return Find(BuildingId);
        }
    }

    /// <summary>The building's part of the name, or none.</summary>
    public Entity FindPart(string name)
    {
        Entity building = Building;
        IReadOnlyList<Entity> parts = Buildings.GetParts(building);
        for (int i = 0; i < parts.Count; i++)
        {
            string partName = _game!.Names.GetName(parts[i]);
            if (partName == name)
            {
                return parts[i];
            }
        }

        return Entity.None;
    }

    /// <summary>How far a ray from the point along +Z goes before it hits a body; the whole distance when it hits none.</summary>
    public float CastAlongZ(float x, float y, float z, float distance)
    {
        Vector3 from = new Vector3(x, y, z);
        Ray ray = new Ray(from, Vector3.UnitZ);
        RayHit hit;
        if (_game!.Physics.Raycast(in ray, distance, LayerMask.All, out hit))
        {
            return hit.Distance;
        }

        return distance;
    }

    /// <summary>How far down a ray from the point goes before it hits a body; the whole distance when it hits none.</summary>
    public float CastDown(float x, float y, float z, float distance)
    {
        Ray ray = new Ray(new Vector3(x, y, z), -Vector3.UnitY);
        RayHit hit;
        if (_game!.Physics.Raycast(in ray, distance, LayerMask.All, out hit))
        {
            return hit.Distance;
        }

        return distance;
    }

    /// <summary>Runs until the ground is built, ten seconds at most.</summary>
    public void RunUntilWalkable()
    {
        for (int i = 0; i < 500 && (i < 3 || _game!.Navigation.Paths.IsBuilding); i++)
        {
            Run();
        }
    }

    private bool IsStill(Entity walker)
    {
        MoverStateType state = _game!.Navigation.Movers.GetState(walker);
        return state == MoverStateType.Idle || state == MoverStateType.Blocked;
    }

    /// <summary>Sends the walker and runs until it stands still, so many seconds at most; where it is then.</summary>
    public Vector3 Walk(Entity walker, Vector3 to, float seconds)
    {
        _game!.Navigation.Movers.MoveTo(walker, to, false);
        int frames = (int)(seconds / FrameSeconds);
        for (int i = 0; i < frames; i++)
        {
            Run();
            if (IsStill(walker))
            {
                break;
            }
        }

        return _game.Transforms.GetWorldPosition(walker);
    }

    /// <summary>The building's row as its scene file holds it.</summary>
    public string Write(Entity entity, string kind)
    {
        ComponentKind? found = _game!.Components.Find(kind);
        found.Should().NotBeNull();
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            found!.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The row read again in place, as the editor does on a live edit.</summary>
    public void ReadAgain(Entity entity, string kind, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        bool read = _game!.Scenes.ReadAgain(entity, kind, document.RootElement);
        read.Should().BeTrue();
    }

    /// <summary>A quick save written, two seconds played, and the save laid back.</summary>
    public void SaveAndLoad()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run(2);
        string problem;
        _game.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
    }

    /// <summary>Applies an effect as a data file writes it.</summary>
    public void Apply(string json, Entity instigator, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement);
        RuleContext context = new RuleContext(instigator, target, _game.Facts, _game.EntityTags, _game.Entities);
        effect.Apply(in context);
    }

    /// <summary>Whether a condition as a data file writes it holds.</summary>
    public bool Ask(string json, Entity instigator, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Condition condition = _game!.Rules.ReadCondition(document.RootElement);
        RuleContext context = new RuleContext(instigator, target, _game.Facts, _game.EntityTags, _game.Entities);
        return condition.Evaluate(in context);
    }

    public int CountWarnings()
    {
        int count = 0;
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) == LogLevel.Warning)
            {
                count++;
            }
        }

        return count;
    }

    public string LogText()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            text.Append(Output.GetText(i));
            text.Append('\n');
        }

        return text.ToString();
    }

    public void Dispose()
    {
        if (_game is not null)
        {
            _game.Dispose();
        }

        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                string text = new string(Output.GetText(i));
                Assert.Fail("An error was logged: " + text);
            }
        }
    }
}

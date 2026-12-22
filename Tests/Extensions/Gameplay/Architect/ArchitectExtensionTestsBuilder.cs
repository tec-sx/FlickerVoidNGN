using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Gameplay.Architect.Tests;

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

    private string? _scene;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public ArchitectExtension Extension { get; } = new ArchitectExtension();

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

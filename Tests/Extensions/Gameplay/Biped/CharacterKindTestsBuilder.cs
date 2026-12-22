using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Extensions.Gameplay.Biped.Tests;

/// <summary>
/// A game listing the Character extension and then the kind a test names (Biped, Quadruped or Volant), reading files from memory
/// over the content built beside the tests (each extension's under <c>Content/Extensions/Name</c>), with no presentation unless a
/// test draws (off screen into a 64 by 64 view, with validation on and no rays traced, skipped where there is no Vulkan 1.3 GPU).
/// Its scene places the actor a test names at the origin as entity 1, over a still floor when asked. Disposing it fails the test
/// on any error logged. Biped's tests hold it; Quadruped's and Volant's link it.
/// </summary>
internal sealed class CharacterKindTestsBuilder : IDisposable
{
    public const string Standing = "Standing.slanim";

    public const string StandingCharacter = "Standing.slcharacter";

    private const string Scene = "Scenes/Test.slscene";

    private readonly List<GameModule> _modules = new List<GameModule>();
    private readonly List<string> _entities = new List<string>();
    private bool _graphics;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public Game Game
    {
        get
        {
            return _game ?? throw new InvalidOperationException("Build first.");
        }
    }

    /// <summary>The actor <see cref="WithActor"/> placed.</summary>
    public Entity Actor
    {
        get
        {
            return Game.Names.Find(new EntityId(1));
        }
    }

    /// <summary>The actor's procedural set-up, once a frame has made it.</summary>
    public ActorRig Rig
    {
        get
        {
            return Game.Animation.Animators.GetRig(Actor) ?? throw new InvalidOperationException("The actor has no rig yet.");
        }
    }

    /// <summary>What the Character extension found on the actor's body.</summary>
    public CharacterRigging Rigging
    {
        get
        {
            CharacterTrait trait = Game.Modules.Get<CharacterExtension>().Trait!;
            return trait.FindRigging(Rig) ?? throw new InvalidOperationException("The actor is no character.");
        }
    }

    /// <summary>Lists the Character extension and then <paramref name="kind"/>, as a game of that kind does.</summary>
    public CharacterKindTestsBuilder WithKind(GameModule kind)
    {
        _modules.Add(new CharacterExtension());
        _modules.Add(kind);
        return this;
    }

    /// <summary>Lists these modules alone, in this order.</summary>
    public CharacterKindTestsBuilder WithModules(params GameModule[] modules)
    {
        _modules.AddRange(modules);
        return this;
    }

    /// <summary>Draws the game on whatever GPU there is, the actor with a mesh look.</summary>
    public CharacterKindTestsBuilder WithGraphics()
    {
        _graphics = true;
        return this;
    }

    public CharacterKindTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    /// <summary>The actor file at <paramref name="path"/>, placed at the origin as entity 1.</summary>
    public CharacterKindTestsBuilder WithActor(string path)
    {
        _entities.Add("""{ "id": "0000000000000001", "name": "Actor", "transform": { "position": [0, 0, 0] }, "animator": { "actor": "PATH" }LOOK }""".Replace("PATH", path, StringComparison.Ordinal));
        return this;
    }

    /// <summary>A still floor 10 m across whose top is at <paramref name="height"/>.</summary>
    public CharacterKindTestsBuilder WithFloor(float height)
    {
        string middle = (height - 0.5f).ToString(CultureInfo.InvariantCulture);
        _entities.Add("""{ "id": "0000000000000002", "name": "Floor", "transform": { "position": [0, MIDDLE, 0] }, "rigidBody": { "shape": { "box": [5, 0.5, 5] } } }""".Replace("MIDDLE", middle, StringComparison.Ordinal));
        return this;
    }

    /// <summary>
    /// The character file <see cref="StandingCharacter"/>: <paramref name="parent"/> posed by <see cref="Standing"/>, a setup on
    /// <paramref name="skeleton"/> whose one node stands the feet.
    /// </summary>
    public CharacterKindTestsBuilder WithStanding(string parent, string skeleton)
    {
        string setup = """
            {
              "skeleton": "SKELETON",
              "scopes": ["FullBody"],
              "nodes": [ { "type": "scope", "id": "full", "scope": "FullBody" }, { "type": "feet", "id": "feet" }, { "type": "output", "id": "output" } ],
              "links": [ { "from": "full", "to": "feet", "input": "Pose" }, { "from": "feet", "to": "output", "input": "Pose" } ]
            }
            """;
        Files.Add(Standing, setup.Replace("SKELETON", skeleton, StringComparison.Ordinal));
        Files.Add(StandingCharacter, """{ "extends": "PARENT", "setup": "Standing.slanim" }""".Replace("PARENT", parent, StringComparison.Ordinal));
        return this;
    }

    public Game Build()
    {
        string look = "";
        if (_graphics)
        {
            look = """, "meshLook": { }""";
        }

        List<string> entities = new List<string>();
        foreach (string entity in _entities)
        {
            entities.Add(entity.Replace("LOOK", look, StringComparison.Ordinal));
        }

        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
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

        if (entities.Count > 0)
        {
            Files.Add(Scene, """{ "entities": [ ENTITIES ] }""".Replace("ENTITIES", string.Join(", ", entities), StringComparison.Ordinal));
            options.StartScene = Scene;
        }

        options.Modules = _modules.ToArray();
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

    public void Run(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            Game.RunFrame();
        }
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

    /// <summary>What was logged, one entry a line.</summary>
    public string Told()
    {
        List<string> lines = new List<string>();
        for (int i = 0; i < Output.Count; i++)
        {
            lines.Add(new string(Output.GetText(i)));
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
        List<string> errors = new List<string>();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                errors.Add(new string(Output.GetText(i)));
            }
        }

        errors.Should().BeEmpty("nothing logged an error");
    }
}

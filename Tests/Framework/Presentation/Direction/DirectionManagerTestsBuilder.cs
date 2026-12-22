using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Direction.Tests;

/// <summary>
/// A playing game with presentation and, by default, no GPU, run in frames of a fiftieth of a second. Content is files in memory;
/// with graphics it draws off screen into a 64 by 64 main view on whatever GPU there is and skips the test where there is none.
/// Disposing it fails the test on any error logged.
/// </summary>
public sealed class DirectionManagerTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;

    public const string Tags = """
        { "tags": [ "Cue.Door", "Cue.Bell", "Track.Test" ] }
        """;

    private string? _scene;
    private bool _presentation = true;
    private bool _playing = true;
    private bool _graphics;
    private string? _mood;
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public DirectionManager Direction
    {
        get
        {
            return _game!.Direction!;
        }
    }

    public DirectionManagerTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    public DirectionManagerTestsBuilder WithScene(string json)
    {
        Files.Add("Start.slscene", json);
        _scene = "Start.slscene";
        return this;
    }

    /// <summary>A game made without presentation, as gameplay tests make it: no Direction.</summary>
    public DirectionManagerTestsBuilder WithoutPresentation()
    {
        _presentation = false;
        return this;
    }

    public DirectionManagerTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    /// <summary>A game drawing on whatever GPU there is; the test is skipped where there is none.</summary>
    /// <summary>The game is started with a mood laid over all, as the command line's <c>--mood</c>.</summary>
    public DirectionManagerTestsBuilder WithMood(string path)
    {
        _mood = path;
        return this;
    }

    public DirectionManagerTestsBuilder WithGraphics()
    {
        _graphics = true;
        return this;
    }

    public Game Build()
    {
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        if (_graphics)
        {
            string content = Path.Combine(AppContext.BaseDirectory, "Content");
            options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        }
        else
        {
            options.Engine.Resources.Sources = new IFileSource[] { Files };
        }

        options.Presentation = _presentation;
        options.TagsFile = "Tags.sltags";
        options.Saves = SavesFolder;
        options.Seed = 3;
        options.StartScene = _scene;
        options.StartPlaying = _playing;
        options.Mood = _mood;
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

    public Entity AddEntity(Vector3 position)
    {
        return AddEntity(position, Quaternion.Identity);
    }

    public Entity AddEntity(Vector3 position, Quaternion rotation)
    {
        Entity entity = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        place.Rotation = rotation;
        _game.Transforms.Add(entity, in place, Entity.None);
        return entity;
    }

    /// <summary>A static box of the half size, such as a wall between a boom's pivot and its camera.</summary>
    public Entity AddWall(Vector3 position, Vector3 halfSize)
    {
        Entity wall = AddEntity(position);
        ShapeHandle shape = _game!.Physics.Shapes.AddBox(halfSize);
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
        _game.Physics.AddBody(wall, description);
        return wall;
    }

    public void Move(Entity entity, Vector3 position)
    {
        Transform place = _game!.Transforms.GetLocal(entity);
        place.Position = position;
        _game.Transforms.SetLocal(entity, in place);
    }

    public void Turn(Entity entity, Quaternion rotation)
    {
        Transform place = _game!.Transforms.GetLocal(entity);
        place.Rotation = rotation;
        _game.Transforms.SetLocal(entity, in place);
    }

    /// <summary>The scene's entity of the sixteen hex digits.</summary>
    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

    /// <summary>A quick save written at the end of the next frame.</summary>
    public void Save()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run();
    }

    /// <summary>The quick save laid back at the end of the next frame.</summary>
    public void Load()
    {
        string problem;
        _game!.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
    }

    public void Apply(string json, Entity instigator, Entity target)
    {
        Effect effect = ReadEffect(json);
        RuleContext context = new RuleContext(instigator, target, _game!.Facts, _game.EntityTags, _game.Entities);
        effect.Apply(in context);
    }

    public Effect ReadEffect(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return _game!.Rules.ReadEffect(document.RootElement.Clone());
    }

    /// <summary>One row of a kind as its scene file holds it.</summary>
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

using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Services.Logging;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Samples.Showcase.Tests;

/// <summary>The showcase with one level loaded, headless or drawn off screen, stepped by hand.</summary>
public sealed class LevelTestsBuilder : IDisposable, ILogOutput
{
    public const int Width = 320;
    public const int Height = 180;

    private readonly ShowcaseSetup _setup = new ShowcaseSetup();
    private Game? _game;

    /// <summary>What was warned of.</summary>
    public List<string> Told { get; } = new List<string>();

    public Game Build(string level, bool draws)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        _setup.Configure(options, content);
        options.StartScene = LevelsModule.GetPath(level);
        options.Engine.ManualTime = true;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { this };
        options.MainView = new RenderViewDescription(Width, Height, RenderLayers.World);
        options.MainView.Srgb = true;
        if (draws)
        {
            options.Engine.Graphics = new GraphicsOptions();
        }

        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
        }

        return _game!;
    }

    public static void Run(Game game, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
        }
    }

    /// <summary>Runs a second, and on until the ways over the level's ground are found, which is work in the background.</summary>
    public static void RunUntilSettled(Game game)
    {
        Run(game, 60);
        long start = Stopwatch.GetTimestamp();
        while (game.Navigation.Paths.IsBuilding && Stopwatch.GetElapsedTime(start).TotalSeconds < 60)
        {
            Run(game, 1);
        }
    }

    /// <summary>How many things of each sort the game holds.</summary>
    public static string Count(Game game)
    {
        return "entities " + game.Entities.Count + ", bodies " + game.Physics.BodyCount + ", shapes " + game.Physics.Shapes.Count + ", areas " + game.Navigation.Areas.Count;
    }

    /// <summary>How many things of each sort the GPU holds once it is done with all that was let go.</summary>
    public static string CountOnGpu(Game game)
    {
        GraphicsManager graphics = game.Engine.Graphics!;
        graphics.Device.WaitIdle();
        GpuMemoryStatistics memory = new GpuMemoryStatistics();
        graphics.Device.GetMemory(ref memory);
        return "meshes " + graphics.Meshes.Count + ", textures " + graphics.Textures.Count + ", materials " + graphics.Materials.Count + ", batches " + game.Graphics!.Batches.Count + ", buffers and pictures " + memory.Objects;
    }

    /// <summary>Runs until the level is the one of the path, which is read in the background.</summary>
    public void RunUntil(Game game, string path)
    {
        long start = Stopwatch.GetTimestamp();
        while (game.Scenes.Main!.Path != path && Stopwatch.GetElapsedTime(start).TotalSeconds < 60)
        {
            Run(game, 1);
        }

        game.Scenes.Main.Path.Should().Be(path);
    }

    public void Write(in LogEntry entry)
    {
        if (entry.Level >= LogLevel.Warning)
        {
            Told.Add(entry.Category + ": " + entry.Message.ToString());
        }
    }

    public void Flush()
    {
    }

    public void Dispose()
    {
        _game?.Dispose();
        _setup.Dispose();
    }
}

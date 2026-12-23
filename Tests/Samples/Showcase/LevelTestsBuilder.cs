using System.IO;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Samples.Showcase.Tests;

/// <summary>The showcase with one level loaded, headless or drawn off screen, stepped by hand.</summary>
public sealed class LevelTestsBuilder : IDisposable
{
    public const int Width = 320;
    public const int Height = 180;

    private readonly ShowcaseSetup _setup = new ShowcaseSetup();
    private Game? _game;

    public Game Build(string level, bool draws)
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        GameOptions options = new GameOptions();
        _setup.Configure(options, content);
        options.StartScene = LevelsModule.GetPath(level);
        options.Engine.ManualTime = true;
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

    public void Dispose()
    {
        _game?.Dispose();
        _setup.Dispose();
    }
}

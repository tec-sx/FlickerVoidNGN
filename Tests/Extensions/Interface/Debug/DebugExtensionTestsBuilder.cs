using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Extensions.Debug.Tests;

/// <summary>A game with the debug extension, its devices played by hand, and with graphics drawing a small main view when asked.</summary>
public sealed class DebugExtensionTestsBuilder : IDisposable
{
    private const float FrameSeconds = 1 / 50f;

    private bool _graphics;
    private bool _shown;
    private bool _views;
    private Game? _game;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 4096);

    public DebugExtension Extension { get; private set; } = new DebugExtension();

    public Game Game => _game ?? throw new InvalidOperationException("Build first.");

    public DebugInterface Page => Extension.Page ?? throw new InvalidOperationException("Build first.");

    public DebugExtensionTestsBuilder WithGraphics()
    {
        _graphics = true;
        return this;
    }

    public DebugExtensionTestsBuilder Shown()
    {
        _shown = true;
        return this;
    }

    /// <summary>With an interface, that shows this assembly's Sign by itself on a screen as large as the view.</summary>
    public DebugExtensionTestsBuilder WithViews()
    {
        _views = true;
        return WithGraphics();
    }

    public DebugWindow Window(string title)
    {
        foreach (DebugWindow window in Page.Windows)
        {
            if (window.Title == title)
            {
                return window;
            }
        }

        throw new ArgumentException("There is no window '" + title + "'.");
    }

    public Game Build()
    {
        Extension = new DebugExtension();
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        if (_shown)
        {
            options.Engine.RunSettings = new string[] { DebugExtension.PageVariable + "=true" };
        }

        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        MemoryFileSource files = new MemoryFileSource("content");
        if (_graphics)
        {
            string content = Path.Combine(AppContext.BaseDirectory, "Content");
            options.Engine.Resources.Sources = new IFileSource[] { files, new FolderSource(content) };
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.Engine.Sound = new SoundOptions();
            options.MainView = new RenderViewDescription(96, 64, RenderLayers.World);
            if (_views)
            {
                options.MainView = new RenderViewDescription(1600, 900, RenderLayers.World);
                options.Interface = true;
                files.Add("Input/Controls.slinput", """{ "actions": [], "contexts": [ { "id": "Input.Context.World", "actions": [] } ], "world": "Input.Context.World" }""");
                options.InputMap = "Input/Controls.slinput";
            }
        }
        else
        {
            options.Engine.Resources.Sources = new IFileSource[] { files };
        }

        options.Modules = new GameModule[] { Extension };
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

        if (_views)
        {
            _game.UI!.AddViews(typeof(DebugExtensionTestsBuilder).Assembly);
            _game.UI.Preview.Open("Sign");
        }

        return _game;
    }

    /// <summary>The log's lines at error level or worse, such as the device's validation.</summary>
    public int Errors()
    {
        int errors = 0;
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                errors++;
            }
        }

        return errors;
    }

    /// <summary>A key pressed and let go in the next frame.</summary>
    public void Tap(Key key)
    {
        Game.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
        Run();
        Game.Engine.Input!.Events.Add(InputEvent.KeyUp(key));
    }

    public void Run(int frames = 1)
    {
        for (int i = 0; i < frames; i++)
        {
            Game.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            Game.RunFrame();
        }
    }

    public void Dispose()
    {
        _game?.Dispose();
    }
}

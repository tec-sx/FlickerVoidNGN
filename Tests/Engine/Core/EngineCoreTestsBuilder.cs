using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;

using Silk.NET.SDL;

using SdlEvent = Silk.NET.SDL.Event;

namespace Straylight.Engine.Tests;

/// <summary>
/// Makes the engine under test from files kept in memory, with a manual clock and no workers. With a window, the engine opens a
/// hidden one and the test is skipped where there is no display or no GPU.
/// </summary>
internal sealed unsafe class EngineCoreTestsBuilder : IDisposable
{
    private readonly MemoryFileSource _files = new MemoryFileSource("Test files");
    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private readonly EngineOptions _options = new EngineOptions();
    private EngineCore? _engine;

    public EngineCoreTestsBuilder()
    {
        _options.Log.Outputs = new ILogOutput[] { _output };
        _options.Resources.Sources = new IFileSource[] { _files };
        _options.Workers = 0;
        _options.ManualTime = true;
    }

    public MemoryFileSource Files => _files;

    public EngineCoreTestsBuilder WithInput()
    {
        _options.Input = true;
        return this;
    }

    /// <summary>Sound without a device: the test pulls it with Render.</summary>
    public EngineCoreTestsBuilder WithSound()
    {
        _options.Sound = new SoundOptions();
        return this;
    }

    public EngineCoreTestsBuilder WithWorkers(int workers)
    {
        _options.Workers = workers;
        return this;
    }

    public EngineCoreTestsBuilder WithSettings(string gameJson, string? playerJson)
    {
        _files.Add("Settings.fvsettings", gameJson);
        _options.SettingsFile = "Settings.fvsettings";
        if (playerJson != null)
        {
            _files.Add("Player.fvsettings", playerJson);
            _options.UserSettingsFile = "Player.fvsettings";
        }

        return this;
    }

    /// <summary>A hidden window of the size, on a device with validation on.</summary>
    public EngineCoreTestsBuilder WithWindow(int width, int height)
    {
        GraphicsOptions graphics = new GraphicsOptions();
        graphics.Window = new WindowOptions();
        graphics.Window.Title = "Engine test";
        graphics.Window.Size = new WindowSize(width, height);
        graphics.Window.Visible = false;
        graphics.Device.Validation = true;
        _options.Graphics = graphics;
        return this;
    }

    public EngineCore Build()
    {
        try
        {
            _engine = EngineCore.Create(_options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
        catch (InvalidOperationException exception) when (_options.Graphics != null)
        {
            Assert.Skip("No window can be opened here: " + exception.Message);
            throw;
        }

        if (_engine.Graphics != null && _engine.Graphics.Window != null && _engine.Graphics.Window.Handles.System == WindowSystem.None)
        {
            Assert.Skip("The video driver here gives windows no surface.");
        }

        return _engine;
    }

    /// <summary>Puts a key event on SDL's queue, as the keyboard would, for the window to read.</summary>
    public static void PushKeyDown(Scancode scancode)
    {
        Sdl sdl = Sdl.GetApi();
        SdlEvent item = default;
        item.Type = (uint)EventType.Keydown;
        item.Key.Keysym.Scancode = scancode;
        int result = sdl.PushEvent(&item);
        result.Should().Be(1, "SDL took the event");
    }

    /// <summary>The messages the log was given at a level or above, one line each.</summary>
    public List<string> GetMessages(LogLevel level)
    {
        List<string> lines = new List<string>();
        if (_engine != null)
        {
            _engine.Log.Flush();
        }

        for (int index = 0; index < _output.Count; index++)
        {
            if (_output.GetLevel(index) >= level)
            {
                lines.Add(new string(_output.GetText(index)));
            }
        }

        return lines;
    }

    public void Dispose()
    {
        if (_engine != null)
        {
            List<string> errors = GetMessages(LogLevel.Error);
            _engine.Dispose();
            errors.Should().BeEmpty("the engine logged no errors");
        }
    }
}

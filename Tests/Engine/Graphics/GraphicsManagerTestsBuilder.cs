using Microsoft.Extensions.Logging;

using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Tests;

/// <summary>
/// Builds the graphics manager under test with validation on, off screen or with a hidden window, skipping the test where the
/// machine has no Vulkan 1.3 GPU or no display. Disposing it fails the test on any error logged.
/// </summary>
internal sealed class GraphicsManagerTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private readonly Log _log;
    private WindowOptions? _window;
    private bool _standInUpscaler;
    private GraphicsFeatures _without;
    private readonly List<string> _expected = new List<string>();
    private GraphicsManager? _graphics;

    public GraphicsManagerTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
        Configuration = new ConfigurationManager(_log.Category("Configuration"));
        Memory = new MemoryManager(new MemoryOptions(), _log.Category("Memory"));
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        ResourceOptions resourceOptions = new ResourceOptions();
        resourceOptions.Sources = new IFileSource[] { Files, new FolderSource(content) };
        Resources = new ResourceManager(resourceOptions, _log.Category("Resources"), Memory);
    }

    /// <summary>The test's own files, found before the engine's built content.</summary>
    public MemoryFileSource Files { get; } = new MemoryFileSource("Test files");

    public MemoryManager Memory { get; }

    public ResourceManager Resources { get; }

    public ConfigurationManager Configuration { get; }

    public InputEvents Events { get; } = new InputEvents();

    public GraphicsManagerTestsBuilder WithHiddenWindow(int width, int height)
    {
        _window = new WindowOptions();
        _window.Title = "Graphics manager test";
        _window.Size = new WindowSize(width, height);
        _window.Visible = false;
        return this;
    }

    /// <summary>Has upscalers stand in for DLSS where the device has none.</summary>
    public GraphicsManagerTestsBuilder WithStandInUpscaler()
    {
        _standInUpscaler = true;
        return this;
    }

    /// <summary>Makes the device as a GPU without the features.</summary>
    public GraphicsManagerTestsBuilder Without(GraphicsFeatures features)
    {
        _without |= features;
        return this;
    }

    /// <summary>How many lines of that level or above hold the text, so a test can tell a problem was told, and told once.</summary>
    public int CountLogged(LogLevel level, string text)
    {
        _log.Flush();
        int count = 0;
        for (int index = 0; index < _output.Count; index++)
        {
            string line = new string(_output.GetText(index));
            if (_output.GetLevel(index) >= level && line.Contains(text, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>An error line holding the text is what the test is about, and does not fail it.</summary>
    public void ExpectError(string text)
    {
        _expected.Add(text);
    }

    public GraphicsManager Build()
    {
        GraphicsOptions options = new GraphicsOptions();
        options.Window = _window;
        options.Device.Validation = true;
        options.Device.StandInUpscaler = _standInUpscaler;
        options.Device.Features &= ~_without;
        options.Device.PipelineCacheFolder = null;
        options.VSync = false;
        try
        {
            _graphics = new GraphicsManager(options, Resources, Configuration, Memory, Events, _log.Category("Graphics"));
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
        catch (InvalidOperationException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_window != null && _graphics.Swapchain == null)
        {
            _graphics.Dispose();
            Assert.Skip("Nothing can be drawn into a window here.");
        }

        return _graphics;
    }

    public void Dispose()
    {
        if (_graphics != null)
        {
            _graphics.Dispose();
        }

        Resources.Dispose();
        Memory.Dispose();
        _log.Flush();
        List<string> errors = new List<string>();
        for (int index = 0; index < _output.Count; index++)
        {
            string line = new string(_output.GetText(index));
            bool wrong = _output.GetLevel(index) >= LogLevel.Error || line.Contains("Vulkan: Validation", StringComparison.Ordinal);
            if (wrong && !IsExpected(line))
            {
                errors.Add(line);
            }
        }

        _log.Dispose();
        errors.Should().BeEmpty("nothing logged an error and the device was used without a warning");
    }

    private bool IsExpected(string line)
    {
        foreach (string text in _expected)
        {
            if (line.Contains(text, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
